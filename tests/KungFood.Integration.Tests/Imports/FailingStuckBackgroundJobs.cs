using Aspire.Hosting.Testing;
using KungFood.DataSources.Postgres;
using KungFood.Integration.Tests.HouseholdsApart;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace KungFood.Integration.Tests.Imports;

/// <summary>What the migration does to the imports and restores left unfinished, on a database of its own.</summary>
public class FailingStuckBackgroundJobs
{
    private const string Before = "AddPublicRecipeLinks";

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Imports_and_restores_unfinished_for_more_than_a_day_are_failed_and_the_others_stay()
    {
        var name = $"stuck_{Guid.NewGuid():N}";
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Databases.Run(admin, $"""CREATE DATABASE "{name}" """);
        try
        {
            var connectionString = new NpgsqlConnectionStringBuilder(
                await System.App.GetConnectionStringAsync(Databases.AdminResource)
            )
            {
                Database = name,
                Pooling = false,
            }.ConnectionString;
            await using var db = new KungFoodDbContext(
                new DbContextOptionsBuilder<KungFoodDbContext>().UseNpgsql(connectionString).Options
            );
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(Before);
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            await Databases.Run(
                connection,
                """
                INSERT INTO "Households" ("Id", "Name") VALUES (@household, 'One');
                INSERT INTO "Imports" ("HouseholdId", "Id", "FileName", "Status", "Failure", "StartedBy", "StartedAt")
                SELECT @household, gen_random_uuid(), name, status, failure, gen_random_uuid(), now() - age
                FROM (VALUES
                    ('stuck queued', 'Queued', NULL, interval '25 hours'),
                    ('stuck fetched', 'Fetched', NULL, interval '3 days'),
                    ('fresh queued', 'Queued', NULL, interval '23 hours'),
                    ('old drafted', 'Drafted', NULL, interval '3 days'),
                    ('old finished', 'Failed', 'TimedOut', interval '3 days')
                ) AS rows (name, status, failure, age);
                INSERT INTO "ArchiveRestores" ("HouseholdId", "Id", "FileName", "Status", "BlobId", "FinishedAt", "StartedBy", "StartedAt", "Size", "RecipesTotal", "RecipesDone")
                SELECT @household, gen_random_uuid(), name, status, @blob, finished, gen_random_uuid(), now() - age, 1, 0, 0
                FROM (VALUES
                    ('stuck queued', 'Queued', NULL::timestamptz, interval '25 hours'),
                    ('stuck running', 'Running', NULL, interval '3 days'),
                    ('fresh running', 'Running', NULL, interval '23 hours'),
                    ('old finished', 'Done', timestamptz '2026-01-01', interval '3 days')
                ) AS rows (name, status, finished, age);
                """,
                ("household", Guid.NewGuid()),
                ("blob", Guid.NewGuid())
            );

            await migrator.MigrateAsync();

            var imports = await Databases.QueryScalarAsync<string>(
                connection,
                """
                SELECT string_agg(concat_ws(' ', "FileName" || ':', "Status", "Failure"), ', ' ORDER BY "FileName")
                FROM "Imports"
                """
            );
            var restores = await Databases.QueryScalarAsync<string>(
                connection,
                """
                SELECT string_agg(
                    concat_ws(' ', "FileName" || ':', "Status", "Failure",
                        CASE WHEN "FinishedAt" > now() - interval '1 hour' THEN 'finished now' END,
                        CASE WHEN "BlobId" IS NOT NULL THEN 'with upload' END),
                    ', ' ORDER BY "FileName")
                FROM "ArchiveRestores"
                """
            );
            await Assert
                .That(imports)
                .IsEqualTo(
                    "fresh queued: Queued, old drafted: Drafted, old finished: Failed TimedOut, "
                        + "stuck fetched: Failed Unexpected, stuck queued: Failed Unexpected"
                );
            await Assert
                .That(restores)
                .IsEqualTo(
                    "fresh running: Running with upload, old finished: Done with upload, "
                        + "stuck queued: Failed Unexpected finished now with upload, "
                        + "stuck running: Failed Unexpected finished now with upload"
                );
        }
        finally
        {
            await Databases.Run(admin, $"""DROP DATABASE "{name}" WITH (FORCE)""");
        }
    }
}
