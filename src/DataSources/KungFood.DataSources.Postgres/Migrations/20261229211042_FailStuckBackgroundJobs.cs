using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <summary>Fails the imports and restores left unfinished for more than a day, which nothing will run again.</summary>
public partial class _20261229211042_FailStuckBackgroundJobs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE "Imports"
            SET "Status" = 'Failed', "Failure" = 'Unexpected'
            WHERE "Status" IN ('Queued', 'Fetched') AND "StartedAt" < now() - interval '1 day';
            """
        );
        migrationBuilder.Sql(
            """
            UPDATE "ArchiveRestores"
            SET "Status" = 'Failed', "Failure" = 'Unexpected', "FinishedAt" = now()
            WHERE "Status" IN ('Queued', 'Running') AND "StartedAt" < now() - interval '1 day';
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) { }
}
