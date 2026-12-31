using Npgsql;

namespace KungFood.Integration.Tests.OAuth;

/// <summary>A lock on one sign-in's row, held until disposed.</summary>
internal sealed class HeldSignInRow(NpgsqlConnection connection, NpgsqlTransaction transaction)
    : IAsyncDisposable
{
    /// <summary>Returns once another backend of the database waits for this lock.</summary>
    public async Task WaitForWaiterAsync()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE @holder = ANY(pg_blocking_pids(pid))",
            connection,
            transaction
        );
        command.Parameters.AddWithValue("holder", connection.ProcessID);
        while (true)
        {
            // A transaction otherwise keeps showing the activity it first read.
            await using (
                var forget = new NpgsqlCommand(
                    "SELECT pg_stat_clear_snapshot()",
                    connection,
                    transaction
                )
            )
                await forget.ExecuteNonQueryAsync(limit.Token);
            if ((long)(await command.ExecuteScalarAsync(limit.Token))! > 0)
                return;
            await Task.Delay(50, limit.Token);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await transaction.RollbackAsync();
        await connection.DisposeAsync();
    }
}
