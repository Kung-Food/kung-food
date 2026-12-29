using System.Security.Cryptography;
using System.Text;
using KungFood.Application.Imports;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Imports;

public class FailingAnImportUnexpectedly
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_page_whose_copy_cannot_be_stored_fails_the_import()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = ServePancakes();
        App.Blobs.FailStoresAfter(sam.HouseholdId, 0);

        var failed = await ImportPageAsync(sam, url);

        await Assert.That(failed.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(failed.Failure).IsEqualTo(ImportFailure.Unexpected);
    }

    [Test]
    public async Task A_fetched_import_whose_copy_cannot_be_read_back_fails()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = ServePancakes();
        App.Blobs.FailReads(sam.HouseholdId);

        var failed = await ImportPageAsync(sam, url);

        await Assert.That(failed.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(failed.Failure).IsEqualTo(ImportFailure.Unexpected);
    }

    [Test]
    public async Task A_second_reading_of_a_drafted_import_that_fails_unexpectedly_leaves_its_draft()
    {
        var sam = await App.CreateHouseholdAsync();
        var drafted = await ImportPageAsync(sam, ServePancakes());
        App.Blobs.FailReads(sam.HouseholdId);

        await App.Send(new BuildImportDraft(sam, drafted.Id));

        var import = await ImportScenes.ReadAsync(App, sam, drafted.Id);
        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft).IsNotNull();
    }

    [Test]
    [Arguments(1, 2)]
    [Arguments(2, 1)]
    public async Task An_import_is_drafted_when_the_database_answers_again_after_refusing_a_step_and_the_record_of_its_failure(
        int firstRefusedUpdate,
        int pageRequests
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var url = ServePancakes();
        var name = $"refuse_{Guid.NewGuid():N}";
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        try
        {
            // A sequence keeps counting when the refused statement is rolled back.
            await Databases.Run(
                admin,
                $"""
                CREATE SEQUENCE {name}_count;
                GRANT USAGE ON SEQUENCE {name}_count TO PUBLIC;
                CREATE FUNCTION {name}() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF nextval('{name}_count') IN ({firstRefusedUpdate}, {firstRefusedUpdate
                    + 1}) THEN
                        RAISE EXCEPTION 'The database does not answer.';
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER {name} BEFORE UPDATE ON "Imports"
                    FOR EACH ROW WHEN (NEW."HouseholdId" = '{sam.HouseholdId}') EXECUTE FUNCTION {name}();
                """
            );

            var import = await ImportPageAsync(sam, url);

            await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
            await Assert.That(App.Pages.CountPageRequests(url)).IsEqualTo(pageRequests);
        }
        finally
        {
            await Databases.Run(
                admin,
                $"""
                DROP TRIGGER IF EXISTS {name} ON "Imports";
                DROP FUNCTION IF EXISTS {name}();
                DROP SEQUENCE IF EXISTS {name}_count;
                """
            );
        }
    }

    [Test]
    public async Task A_fetch_run_again_after_its_import_was_marked_fetched_still_gets_it_drafted()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        var content = Encoding.UTF8.GetBytes(ImportScenes.CreatePancakesHtml());
        var blob = await App.Blobs.StoreAsync(sam.HouseholdId, new Blob(content, "text/html"));
        var fetched = new Import(
            Guid.NewGuid(),
            url,
            ImportStatus.Fetched,
            sam.AccountId,
            App.Clock.GetUtcNow(),
            null,
            new ImportSnapshot(
                blob,
                url,
                App.Clock.GetUtcNow(),
                Convert.ToHexStringLower(SHA256.HashData(content)),
                "text/html",
                content.Length
            )
        );
        await App.UsePortAsync<IImportRepository, bool>(async imports =>
        {
            await imports.AddAsync(sam.HouseholdId, fetched);
            return true;
        });

        await App.Send(new FetchImport(sam, fetched.Id));
        var import = await ImportScenes.WaitUntilSettledAsync(App, sam, fetched.Id);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(App.Pages.CountPageRequests(url)).IsEqualTo(0);
    }

    private Uri ServePancakes()
    {
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(url, ImportScenes.CreatePancakesHtml());
        return url;
    }

    private async Task<Import> ImportPageAsync(Caller caller, Uri url)
    {
        var started = await ImportScenes.StartImportAsync(App, caller, url);
        return await ImportScenes.WaitUntilSettledAsync(App, caller, started.Id);
    }
}
