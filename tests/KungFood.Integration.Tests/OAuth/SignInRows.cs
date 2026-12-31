using Aspire.Hosting.Testing;
using Npgsql;

namespace KungFood.Integration.Tests.OAuth;

/// <summary>Reaches behind the API for what a test cannot wait for or do there: time passing, a disabled account, a database that fails or stalls.</summary>
internal static class SignInRows
{
    /// <summary>Moves one sign-in and its tokens back in time, as if they had been made that much earlier.</summary>
    public static Task AgeAsync(RunningSystem system, Guid signIn, TimeSpan by) =>
        ExecuteAsync(
            system,
            """
            UPDATE "OAuthGrants"
            SET "CreationDate" = "CreationDate" - @by, "LastUsedAt" = "LastUsedAt" - @by
            WHERE "Id" = @id;
            UPDATE "OAuthTokens"
            SET "CreationDate" = "CreationDate" - @by,
                "ExpirationDate" = "ExpirationDate" - @by,
                "RedemptionDate" = "RedemptionDate" - @by
            WHERE "AuthorizationId" = @id;
            """,
            signIn,
            by
        );

    public static Task DisableOwnerAsync(RunningSystem system, Guid signIn) =>
        ExecuteAsync(
            system,
            """
            UPDATE "Accounts" SET "DisabledAt" = now()
            WHERE "Id" = (SELECT "Subject"::uuid FROM "OAuthGrants" WHERE "Id" = @id)
            """,
            signIn
        );

    public static Task EnableOwnerAsync(RunningSystem system, Guid signIn) =>
        ExecuteAsync(
            system,
            """
            UPDATE "Accounts" SET "DisabledAt" = NULL
            WHERE "Id" = (SELECT "Subject"::uuid FROM "OAuthGrants" WHERE "Id" = @id)
            """,
            signIn
        );

    /// <summary>Makes the database fail any revocation of this one sign-in, until <see cref="AllowEndingAsync"/>.</summary>
    public static Task BlockEndingAsync(RunningSystem system, Guid signIn) =>
        RunAsync(
            system,
            $"""
            CREATE FUNCTION "block_{signIn:N}"() RETURNS trigger LANGUAGE plpgsql AS
                $$ BEGIN RAISE EXCEPTION 'the test blocks this'; END $$;
            CREATE TRIGGER "block_{signIn:N}" BEFORE UPDATE ON "OAuthGrants" FOR EACH ROW
                WHEN (OLD."Id" = '{signIn}' AND NEW."Status" = 'revoked') EXECUTE FUNCTION "block_{signIn:N}"();
            """
        );

    public static Task AllowEndingAsync(RunningSystem system, Guid signIn) =>
        RunAsync(
            system,
            $"""
            DROP TRIGGER "block_{signIn:N}" ON "OAuthGrants";
            DROP FUNCTION "block_{signIn:N}"();
            """
        );

    /// <summary>Holds the sign-in's row, so that anything writing it waits until the returned lock is disposed.</summary>
    public static async Task<HeldSignInRow> LockAsync(RunningSystem system, Guid signIn)
    {
        var connection = await OpenAsync(system);
        var transaction = await connection.BeginTransactionAsync();
        await using var command = new NpgsqlCommand(
            """SELECT 1 FROM "OAuthGrants" WHERE "Id" = @id FOR UPDATE""",
            connection,
            transaction
        );
        command.Parameters.AddWithValue("id", signIn);
        await command.ExecuteNonQueryAsync();
        return new HeldSignInRow(connection, transaction);
    }

    /// <summary>Reads the status of the sign-in's row, or null when there is no row.</summary>
    public static async Task<string?> ReadStatusAsync(RunningSystem system, Guid signIn)
    {
        await using var connection = await OpenAsync(system);
        await using var command = new NpgsqlCommand(
            """SELECT "Status" FROM "OAuthGrants" WHERE "Id" = @id""",
            connection
        );
        command.Parameters.AddWithValue("id", signIn);
        return await command.ExecuteScalarAsync() as string;
    }

    public static Task DisableAsync(RunningSystem system, string email) =>
        RunAsync(
            system,
            $"""UPDATE "Accounts" SET "DisabledAt" = now() WHERE "Email" = '{email}'"""
        );

    private static async Task<NpgsqlConnection> OpenAsync(RunningSystem system)
    {
        var connection = new NpgsqlConnection(
            await system.App.GetConnectionStringAsync("kungfood")
        );
        await connection.OpenAsync();
        return connection;
    }

    private static async Task RunAsync(RunningSystem system, string sql)
    {
        await using var connection = await OpenAsync(system);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task ExecuteAsync(
        RunningSystem system,
        string sql,
        Guid signIn,
        TimeSpan? by = null
    )
    {
        await using var connection = await OpenAsync(system);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", signIn);
        if (by is { } interval)
            command.Parameters.AddWithValue("by", interval);
        await Assert.That(await command.ExecuteNonQueryAsync()).IsGreaterThan(0);
    }
}
