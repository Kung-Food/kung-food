using System.Net;
using System.Text;
using KungFood.Application.Imports;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Imports;

[NotInParallel(nameof(TimedUseCaseSystem))]
public class TimingOutAnImport
{
    [ClassDataSource<TimedUseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required TimedUseCaseSystem App { get; init; }

    [Test]
    public async Task A_page_not_fetched_in_the_time_allowed_fails_the_import()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.Hold(url);
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        await Eventually.MustHoldAsync(
            () => Task.FromResult(App.Pages.CountPageRequests(url) == 1),
            "the page to be asked for"
        );

        await App.WaitPastDefaultLimitAsync();
        App.Timers.Pass(ImportRules.FetchBudget);
        var failed = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);

        await Assert.That(failed.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(failed.Failure).IsEqualTo(ImportFailure.TimedOut);
    }

    [Test]
    public async Task A_time_limit_that_ends_in_a_failed_cleanup_still_fails_the_import_as_timed_out()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(url, ImportScenes.CreatePancakesHtml());
        var hold = App.Blobs.HoldStoreAfter(sam.HouseholdId, 0, uncancellable: true);
        App.Blobs.RefuseRemovals(sam.HouseholdId);
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        await hold.WaitUntilReachedAsync();

        App.Timers.Pass(ImportRules.FetchBudget);
        hold.Release();
        var failed = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);

        await Assert.That(failed.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(failed.Failure).IsEqualTo(ImportFailure.TimedOut);
    }

    [Test]
    public async Task A_second_reading_of_a_drafted_import_that_runs_out_of_time_leaves_its_draft()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(
            url,
            RecipePageHtml
                .BuildRecipePage(null, ["2 eggs"], ["Cook."])
                .Replace("<h1></h1>", $"<h1>Stew {tag}</h1>")
        );
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);
        var hold = App.Models.HoldCall(ModelAsk.Mentioning(tag));
        var again = App.Send(new BuildImportDraft(sam, started.Id));
        await hold.WaitUntilReachedAsync();

        App.Timers.Pass(ImportRules.ReadBudget + 2 * App.Models.RequestTimeout);
        await again;

        var import = await ImportScenes.ReadAsync(App, sam, started.Id);
        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft).IsNotNull();
    }

    [Test]
    public async Task A_page_not_read_in_the_time_allowed_fails_the_import()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var hold = App.Models.HoldCall(ModelAsk.Mentioning(tag));
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(url, $"<html><body><p>Stew {tag}</p></body></html>");
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        await hold.WaitUntilReachedAsync();

        await App.WaitPastDefaultLimitAsync();
        App.Timers.Pass(ImportRules.ReadBudget + 2 * App.Models.RequestTimeout);
        var failed = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);

        await Assert.That(failed.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(failed.Failure).IsEqualTo(ImportFailure.TimedOut);
    }

    [Test]
    public async Task A_photo_not_copied_in_the_time_allowed_fails_and_leaves_the_draft()
    {
        var sam = await App.CreateHouseholdAsync();
        var picture = App.Pages.CreateUrl("p.jpg");
        App.Pages.ServeImage(picture, GeneratedPictures.CreatePng(1200, 800));
        App.Pages.HoldImage(picture);
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(
            url,
            RecipePageHtml.BuildRecipePage(
                "Stew",
                ["2 eggs"],
                ["Cook."],
                image: picture.AbsoluteUri
            )
        );
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        await Eventually.MustHoldAsync(
            () => Task.FromResult(App.Pages.CountImageRequests(picture) == 1),
            "the picture to be asked for"
        );

        await App.WaitPastDefaultLimitAsync();
        App.Timers.Pass(ImportRules.ImageBudget);
        await Eventually.MustHoldAsync(
            async () =>
                (await ImportScenes.ReadAsync(App, sam, started.Id)).Image?.State
                != ImportImageState.Fetching,
            "the photo to stop being fetched",
            30
        );

        var import = await ImportScenes.ReadAsync(App, sam, started.Id);
        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Image!.Failure).IsEqualTo(ImportImageFailure.TimedOut);
    }

    [Test]
    public async Task A_photo_whose_time_ends_in_a_failed_cleanup_still_fails_as_timed_out()
    {
        var sam = await App.CreateHouseholdAsync();
        var picture = App.Pages.CreateUrl("p.jpg");
        App.Pages.ServeImage(picture, GeneratedPictures.CreatePng(1200, 800));
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(
            url,
            RecipePageHtml.BuildRecipePage(
                "Stew",
                ["2 eggs"],
                ["Cook."],
                image: picture.AbsoluteUri
            )
        );
        var photo = App.Blobs.HoldStoreAfter(sam.HouseholdId, 1, uncancellable: true);
        App.Blobs.RefuseRemovals(sam.HouseholdId);
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        await photo.WaitUntilReachedAsync();

        App.Timers.Pass(ImportRules.ImageBudget);
        photo.Release();
        await Eventually.MustHoldAsync(
            async () =>
                (await ImportScenes.ReadAsync(App, sam, started.Id)).Image?.State
                == ImportImageState.Failed,
            "the photo to be failed",
            30
        );

        var import = await ImportScenes.ReadAsync(App, sam, started.Id);
        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Image!.Failure).IsEqualTo(ImportImageFailure.TimedOut);
    }

    [Test]
    public async Task A_model_that_takes_all_its_time_for_both_calls_and_does_not_answer_still_leaves_a_draft()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var wholePage = App.Models.HoldCall(ask =>
            ask.Capability == ModelCapability.ExtractRecipe && ModelAsk.Mentioning(tag)(ask)
        );
        var lines = App.Models.HoldCall(ask =>
            ask.Capability == ModelCapability.ReadIngredientLines && ModelAsk.Mentioning(tag)(ask)
        );
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(
            url,
            RecipePageHtml
                .BuildRecipePage(null, [$"juice of ½ lemon {tag}"], ["Cook."])
                .Replace("<h1></h1>", $"<h1>Stew {tag}</h1>")
        );
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        await wholePage.WaitUntilReachedAsync();

        await App.WaitPastDefaultLimitAsync();
        // The reading takes a minute of its own on top of the model's two calls.
        App.Timers.Pass(TimeSpan.FromMinutes(1));
        App.Timers.Pass(App.Models.RequestTimeout);
        wholePage.Release();
        await lines.WaitUntilReachedAsync();
        App.Timers.Pass(App.Models.RequestTimeout);
        lines.Release();
        var drafted = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);

        await Assert.That(drafted.Status).IsEqualTo(ImportStatus.Drafted);
    }
}
