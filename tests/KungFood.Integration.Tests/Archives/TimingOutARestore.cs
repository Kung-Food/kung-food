using KungFood.Domain.Archives;
using KungFood.Domain.Blobs;
using KungFood.Domain.RecipePhotos;
using KungFood.Integration.Tests.Export;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Archives;

[NotInParallel(nameof(TimedUseCaseSystem))]
public class TimingOutARestore
{
    [ClassDataSource<TimedUseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required TimedUseCaseSystem App { get; init; }

    [Test]
    public async Task A_restore_not_finished_in_the_time_allowed_fails_and_what_it_added_still_gets_its_sizes()
    {
        var world = await SamsArchive.StartAsync(App);
        await App.Photograph(world.Sam, world.Toast, GeneratedPictures.CreatePng(401, 301));
        var zip = ArchiveFiles.Zip(await App.Download(world.Sam));
        var hold = App.Blobs.HoldStoreAfter(world.Lee.HouseholdId, 2);

        var started = (await App.StartRestoreAsync(world.Lee, zip)).Value;
        await hold.WaitUntilReachedAsync();
        await App.WaitPastDefaultLimitAsync();
        App.Timers.Pass(ArchiveRules.RestoreBudget);
        var failed = await App.WaitUntilSettledAsync(world.Lee, started.Id);

        await Assert.That(failed.Status).IsEqualTo(ArchiveRestoreStatus.Failed);
        await Assert.That(failed.Failure).IsEqualTo(ArchiveProblem.Unexpected);
        await Eventually.MustHoldAsync(
            async () =>
                await App.UsePortAsync<IBlobStore, Blob?>(blobs =>
                    blobs.ReadAsync(world.Lee.HouseholdId, started.Blob!.Value)
                )
                    is null,
            "the upload to be removed"
        );
        await App.WaitUntilPhotosSettledAsync(world.Lee);
        var photos = new List<RecipePhotoState>();
        foreach (var listing in await App.ListRecipesAsync(world.Lee))
            if ((await App.Read(world.Lee, listing.Id)).Photo is { } photo)
                photos.Add(photo.State);
        await Assert.That(photos).IsEquivalentTo([RecipePhotoState.Ready]);
    }
}
