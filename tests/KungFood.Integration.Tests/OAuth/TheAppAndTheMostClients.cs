using Aspire.Hosting.Testing;
using Npgsql;

namespace KungFood.Integration.Tests.OAuth;

/// <summary>The most client rows the server keeps does not count the mobile app. Alone, because it fills the table every client shares.</summary>
[NotInParallel]
public class TheAppAndTheMostClients
{
    private const int MaxClients = 500;
    private const string Filler = "https://filler.example.invalid/";

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    private async Task RunAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(
            await System.App.GetConnectionStringAsync("kungfood")
        );
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private Task<HttpResponseMessage> AuthorizeNewClientAsync(OAuthPerson person) =>
        person.Browser.Get(
            new OAuthRequest(
                System.Clients.ServeDocument(Guid.NewGuid().ToString("N"), [OAuthRequest.Redirect]),
                person.Browser.Origin
            ).AuthorizePath
        );

    [Test]
    public async Task The_app_signs_in_when_the_clients_are_full_and_takes_none_of_their_places()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        const string app =
            """(SELECT "Id" FROM "OAuthClients" WHERE "ClientId" = 'kungfood-app')""";
        try
        {
            await RunAsync(
                $"""
                DELETE FROM "OAuthTokens" WHERE "ApplicationId" = {app};
                DELETE FROM "OAuthGrants" WHERE "ApplicationId" = {app};
                DELETE FROM "OAuthClients" WHERE "ClientId" = 'kungfood-app';
                INSERT INTO "OAuthClients" ("Id", "ClientId")
                SELECT gen_random_uuid(), '{Filler}' || n
                FROM generate_series(1, {MaxClients} - (SELECT count(*)::int FROM "OAuthClients")) AS n;
                """
            );

            using var phone = await AppPhone.SignInAsync(System, person);
            await RunAsync($"""DELETE FROM "OAuthClients" WHERE "ClientId" = '{Filler}1'""");
            var lastPlace = await AuthorizeNewClientAsync(person);
            var overFull = await AuthorizeNewClientAsync(person);

            await Assert
                .That(lastPlace.Headers.Location?.OriginalString ?? "")
                .StartsWith("/consent?");
            await Assert
                .That(overFull.Headers.Location?.OriginalString ?? "")
                .DoesNotStartWith("/consent");
        }
        finally
        {
            await RunAsync($"""DELETE FROM "OAuthClients" WHERE "ClientId" LIKE '{Filler}%'""");
        }
    }
}
