using KungFood.Domain.Archives;
using KungFood.Domain.RecipePhotos;
using KungFood.Integration.Tests.Export;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Archives;

[NotInParallel(nameof(RestartableUseCaseSystem))]
public class ResumingARestore
{
    [ClassDataSource<RestartableUseCaseSystem>(Shared = SharedType.None)]
    public required RestartableUseCaseSystem App { get; init; }

    [Test]
    public async Task A_restore_stopped_with_the_app_finishes_after_the_start_with_nothing_twice_or_missing()
    {
        var world = await SamsArchive.StartAsync(App);
        await App.Photograph(world.Sam, world.Toast, GeneratedPictures.CreatePng(401, 301));
        await App.CookAsync(world.Sam, world.Pie.Id, new DateOnly(2026, 12, 6));
        await App.CookAsync(world.Sam, world.Toast.Id, new DateOnly(2026, 12, 6));
        var zip = ArchiveFiles.Zip(await App.Download(world.Sam));
        var hold = App.Blobs.HoldStoreAfter(world.Lee.HouseholdId, 2);
        var started = (await App.StartRestoreAsync(world.Lee, zip)).Value;
        await hold.WaitUntilReachedAsync();

        await App.RestartAsync();
        var done = await App.WaitUntilSettledAsync(world.Lee, started.Id);

        await Assert.That(done.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await App.WaitUntilPhotosSettledAsync(world.Lee);
        var recipes = await App.ListRecipesAsync(world.Lee);
        await Assert.That(recipes.Count).IsEqualTo(2);
        foreach (var listing in recipes)
        {
            var photo = (await App.Read(world.Lee, listing.Id)).Photo;
            await Assert.That(photo?.State).IsEqualTo(RecipePhotoState.Ready);
            var entries = await App.ListCookLogAsync(world.Lee, listing.Id);
            await Assert.That(entries.Count).IsEqualTo(1);
        }
    }
}
