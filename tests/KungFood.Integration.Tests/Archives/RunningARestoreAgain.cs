using System.Text.Json;
using FluentResults;
using KungFood.Application.Archives;
using KungFood.Domain.Archives;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Export;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using KungFood.Testing;
using static KungFood.Integration.Tests.Export.ExportScenes;

namespace KungFood.Integration.Tests.Archives;

public class RunningARestoreAgain
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_resumed_restore_that_fails_still_gets_the_first_runs_photo_its_sizes()
    {
        var lee = await App.CreateHouseholdAsync();
        var recipe = await App.Make(lee, "Pie");
        await KeepProcessingPhotoAsync(lee, recipe);
        var restore = await KeepRestoreAsync(
            lee,
            ArchiveRestoreStatus.Running,
            new BlobId(Guid.NewGuid())
        );

        await App.Send(new RunArchiveRestore(lee, restore));

        var settled = await App.WaitUntilSettledAsync(lee, restore);
        await Assert.That(settled.Status).IsEqualTo(ArchiveRestoreStatus.Failed);
        await AssertPhotoBecomesReadyAsync(lee, recipe.Id);
    }

    [Test]
    [Arguments(ArchiveRestoreStatus.Done)]
    [Arguments(ArchiveRestoreStatus.Failed)]
    public async Task A_settled_restore_sent_again_gets_a_photo_still_processing_its_sizes(
        ArchiveRestoreStatus settled
    )
    {
        var lee = await App.CreateHouseholdAsync();
        var recipe = await App.Make(lee, "Pie");
        await KeepProcessingPhotoAsync(lee, recipe);
        var restore = await KeepRestoreAsync(lee, settled, null);

        await App.Send(new RunArchiveRestore(lee, restore));

        await AssertPhotoBecomesReadyAsync(lee, recipe.Id);
    }

    [Test]
    public async Task A_recipe_the_household_had_before_is_left_without_the_archives_photo_and_cook_log()
    {
        var world = await SamsArchive.StartAsync(App);
        await App.CookAsync(world.Sam, world.Pie.Id, new DateOnly(2026, 12, 6));
        var zip = await ZipPieAloneAsync(world);
        var had = ExportFixtures.CreateImportedApplePie(ExportFixtures.CreateOwnIdGenerator()) with
        {
            CreatedAt = Today.AddDays(-1),
        };
        await App.Keep(world.Lee, had);

        var done = await ResumeAsync(world.Lee, zip);

        await Assert.That(done.Summary!.AlreadyHere).IsEqualTo(1);
        await Assert.That((await App.Read(world.Lee, had.Id)).Photo).IsNull();
        await Assert.That(await App.ListCookLogAsync(world.Lee, had.Id)).IsEmpty();
    }

    [Test]
    public async Task A_cook_log_stopped_after_its_first_entry_gets_the_rest()
    {
        var world = await SamsArchive.StartAsync(App);
        DateOnly[] cooked = [new(2026, 12, 5), new(2026, 12, 6)];
        foreach (var day in cooked)
            await App.CookAsync(world.Sam, world.Pie.Id, day);
        var zip = await ZipPieAloneAsync(world);
        var added = ExportFixtures.CreateImportedApplePie(
            ExportFixtures.CreateOwnIdGenerator()
        ) with
        {
            CreatedAt = Today,
        };
        await App.Keep(world.Lee, added);
        await App.CookAsync(world.Lee, added.Id, ReadFirstCookedOn(await App.Download(world.Sam)));

        await ResumeAsync(world.Lee, zip);

        var entries = await App.ListCookLogAsync(world.Lee, added.Id);
        await Assert.That(entries.Select(e => e.CookedOn)).IsEquivalentTo(cooked);
    }

    [Test]
    public async Task A_recipe_already_counted_as_done_is_left_as_it_is_even_when_the_one_in_flight_is_the_same()
    {
        var world = await SamsArchive.StartAsync(App);
        await App.CookAsync(world.Sam, world.Pie.Id, new DateOnly(2026, 12, 6));
        var archive = await App.Download(world.Sam);
        (string Path, byte[] Bytes)[] pie =
        [
            .. archive
                .Paths.Where(path => !path.Contains(GetFileStem(world.Toast)))
                .Select(path => (path, archive.ReadBytes(path))),
        ];
        string[] twice = [ArchiveRules.RecipesFolder, ArchiveRules.CookLogFolder];
        var zip = ArchiveFiles.Zip([
            .. pie,
            .. twice.SelectMany(folder =>
                pie.Where(file => file.Path.StartsWith(folder))
                    .Select(file => (file.Path.Insert(folder.Length, "again-"), file.Bytes))
            ),
        ]);
        var added = ExportFixtures.CreateImportedApplePie(
            ExportFixtures.CreateOwnIdGenerator()
        ) with
        {
            CreatedAt = Today,
        };
        await App.Keep(world.Lee, added);

        var done = await ResumeAsync(world.Lee, zip, recipesDone: 1);

        await Assert.That(done.Summary!.AlreadyHere).IsEqualTo(2);
        await Assert.That((await App.Read(world.Lee, added.Id)).Photo).IsNull();
        await Assert.That(await App.ListCookLogAsync(world.Lee, added.Id)).IsEmpty();
    }

    [Test]
    public async Task The_progress_of_a_resumed_restore_never_goes_down()
    {
        var world = await SamsArchive.StartAsync(App);
        await App.Photograph(world.Sam, world.Toast, GeneratedPictures.CreatePng(401, 301));
        var restore = await KeepStoppedRestoreAsync(
            world.Lee,
            ArchiveFiles.Zip(await App.Download(world.Sam)),
            recipesDone: 2
        );
        var secondPhoto = App.Blobs.HoldStoreAfter(world.Lee.HouseholdId, 1);

        var again = App.Send(new RunArchiveRestore(world.Lee, restore));
        await secondPhoto.WaitUntilReachedAsync();
        var underway = await App.Send<Result<ArchiveRestore>>(
            new GetArchiveRestore(world.Lee, restore)
        );
        secondPhoto.Release();
        await again;

        await Assert.That(underway.Value.RecipesDone).IsEqualTo(2);
    }

    [Test]
    public async Task A_removal_of_the_upload_that_times_out_still_gets_the_photos_their_sizes()
    {
        var world = await SamsArchive.StartAsync(App);
        App.Blobs.TimeOutRemovals(world.Lee.HouseholdId);

        var done = await App.BringInArchiveAsync(world.Lee, world.Zip);

        await Assert.That(done.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await App.WaitUntilPhotosSettledAsync(world.Lee);
    }

    private static DateOnly ReadFirstCookedOn(ReadArchive archive)
    {
        var file = archive.Paths.Single(p => p.StartsWith(ArchiveRules.CookLogFolder));
        using var log = JsonDocument.Parse(archive.ReadBytes(file));
        return DateOnly.Parse(
            log.RootElement.GetProperty("entries")[0].GetProperty("cookedOn").GetString()!
        );
    }

    private async Task<byte[]> ZipPieAloneAsync(SamsArchive world)
    {
        var archive = await App.Download(world.Sam);
        var toast = GetFileStem(world.Toast);
        return ArchiveFiles.Zip([
            .. archive
                .Paths.Where(path => !path.Contains(toast))
                .Select(path => (path, archive.ReadBytes(path))),
        ]);
    }

    /// <summary>Puts up a restore that was stopped after it recorded that many recipes as done, and sends it again.</summary>
    private async Task<ArchiveRestore> ResumeAsync(Caller who, byte[] zip, int recipesDone = 0)
    {
        var restore = await KeepStoppedRestoreAsync(who, zip, recipesDone);
        await App.Send(new RunArchiveRestore(who, restore));
        var done = await App.WaitUntilSettledAsync(who, restore);
        await Assert.That(done.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        return done;
    }

    private async Task<Guid> KeepStoppedRestoreAsync(Caller who, byte[] zip, int recipesDone)
    {
        var upload = await App.UsePortAsync<IBlobStore, BlobId>(blobs =>
            blobs.StoreAsync(who.HouseholdId, new Blob(zip, "application/zip"))
        );
        return await KeepRestoreAsync(who, ArchiveRestoreStatus.Running, upload, recipesDone);
    }

    private Task<Guid> KeepRestoreAsync(
        Caller who,
        ArchiveRestoreStatus status,
        BlobId? upload,
        int recipesDone = 0
    ) =>
        App.UsePortAsync<IArchiveRestoreRepository, Guid>(async restores =>
        {
            var restore = new ArchiveRestore(
                Guid.CreateVersion7(),
                who.AccountId,
                Today,
                "kung-food.zip",
                1,
                status,
                upload,
                RecipesDone: recipesDone
            );
            await restores.AddAsync(who.HouseholdId, restore);
            return restore.Id;
        });

    /// <summary>Keeps a photo as processing with no message to make its sizes, as a run that lost it leaves one.</summary>
    private async Task KeepProcessingPhotoAsync(Caller who, Recipe recipe)
    {
        var original = await App.UsePortAsync<IBlobStore, BlobId>(blobs =>
            blobs.StoreAsync(
                who.HouseholdId,
                new Blob(GeneratedPictures.CreatePng(400, 300), "image/png")
            )
        );
        await App.UsePortAsync<IRecipePhotoRepository, RecipePhoto?>(photos =>
            photos.ReplaceAsync(
                who.HouseholdId,
                new RecipePhoto(
                    Guid.CreateVersion7(),
                    recipe.Id,
                    original,
                    KungFood.Domain.Images.ImageFormat.Png,
                    400,
                    300,
                    RecipePhotoState.Processing,
                    who.AccountId,
                    Today
                )
            )
        );
    }

    private Task AssertPhotoBecomesReadyAsync(Caller who, Guid recipeId) =>
        Eventually.MustHoldAsync(
            async () => (await App.Read(who, recipeId)).Photo is { State: RecipePhotoState.Ready },
            "the photo to get its sizes",
            60
        );
}
