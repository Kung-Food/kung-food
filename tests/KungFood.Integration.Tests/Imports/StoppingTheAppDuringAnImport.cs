using KungFood.Domain.Imports;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Imports;

[NotInParallel(nameof(RestartableUseCaseSystem))]
public class StoppingTheAppDuringAnImport
{
    [ClassDataSource<RestartableUseCaseSystem>(Shared = SharedType.None)]
    public required RestartableUseCaseSystem App { get; init; }

    [Test]
    public async Task An_import_being_fetched_when_the_app_stops_is_drafted_after_the_start()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(url, ImportScenes.CreatePancakesHtml());
        var release = App.Pages.Hold(url);
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        await Eventually.MustHoldAsync(
            () => Task.FromResult(App.Pages.CountPageRequests(url) == 1),
            "the page to be asked for"
        );

        await App.RestartAsync();
        var waiting = await ImportScenes.ReadAsync(App, sam, started.Id);
        release();
        var drafted = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);

        await Assert.That(waiting.Status).IsEqualTo(ImportStatus.Queued);
        await Assert.That(drafted.Status).IsEqualTo(ImportStatus.Drafted);
    }
}
