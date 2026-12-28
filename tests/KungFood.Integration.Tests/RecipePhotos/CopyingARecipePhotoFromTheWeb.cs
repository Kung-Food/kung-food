using System.Text;
using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Application.Storage;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Domain.Storage;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.RecipePhotos;

public class CopyingARecipePhotoFromTheWeb
{
    private const int Mb = 1_048_576;

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Uri ServePicture(byte[] picture)
    {
        var url = App.Pages.CreateUrl("soup.jpg");
        App.Pages.ServeImage(url, picture);
        return url;
    }

    private Uri ServePage(string? image, Uri? final = null)
    {
        var page = App.Pages.CreateUrl("soup");
        App.Pages.Serve(
            page,
            new FetchedPage(
                Encoding.UTF8.GetBytes(
                    RecipePageHtml.BuildRecipePage(
                        "Barley soup",
                        ["1 cup barley"],
                        ["Simmer."],
                        image: image
                    )
                ),
                final ?? page,
                "text/html"
            )
        );
        return page;
    }

    private Task<Result<RecipePhotoCopied>> CopyAsync(
        PhotoWorld photos,
        Uri address,
        bool isPage = false,
        bool confirm = false,
        Caller? caller = null
    ) =>
        App.Send<Result<RecipePhotoCopied>>(
            new CopyRecipePhoto(
                caller ?? photos.Sam,
                photos.Recipe.Id,
                address.OriginalString,
                isPage,
                confirm
            )
        );

    private async Task<PhotoWorld> StartWithAPhotoAsync()
    {
        var photos = await PhotoWorld.StartAsync(App);
        await photos.AddAsync(GeneratedPictures.CreatePng(400, 300));
        await photos.WaitUntilSettledAsync();
        return photos;
    }

    private async Task AssertPhotoKeptAsync(PhotoWorld photos, RecipePhoto before, int blobs)
    {
        await Assert.That((await photos.ReadAsync()).Photo!.Id).IsEqualTo(before.Id);
        await Assert.That(photos.Blobs).IsEqualTo(blobs);
    }

    [Test]
    public async Task A_pictures_address_gives_a_recipe_its_photo_which_becomes_ready()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var picture = GeneratedPictures.CreatePng(1200, 800);
        var address = App.Pages.CreateUrl("soup.jpg");
        var final = App.Pages.CreateUrl("moved.jpg");
        App.Pages.ServeImage(address, picture, final: final);

        var copied = await CopyAsync(photos, address);

        await Assert.That(copied.IsSuccess).IsTrue();
        await Assert
            .That(copied.Value)
            .IsEqualTo(new RecipePhotoCopied(photos.Recipe.Id, "Omelette", false, final));
        var ready = await photos.WaitUntilSettledAsync();
        await Assert.That(ready.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That((ready.Width, ready.Height)).IsEqualTo((1200, 800));
        await Assert.That(ready.AddedBy).IsEqualTo(photos.Sam.AccountId);
        var original = await App.UsePortAsync<IBlobStore, Blob?>(blobs =>
            blobs.ReadAsync(photos.Sam.HouseholdId, ready.Original)
        );
        await Assert.That(original!.Content).IsEquivalentTo(picture);
    }

    [Test]
    public async Task A_pages_relative_photo_address_is_resolved_against_its_final_address()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var site = $"https://www.recipes.example/{Guid.NewGuid():N}";
        var resolved = new Uri($"{site}/a/img/soup.jpg");
        App.Pages.ServeImage(resolved, GeneratedPictures.CreatePng(1200, 800));
        var page = ServePage("../img/soup.jpg", new Uri($"{site}/a/b/soup"));

        var copied = await CopyAsync(photos, page, isPage: true);

        await Assert.That(copied.IsSuccess).IsTrue();
        await Assert.That(copied.Value.From).IsEqualTo(resolved);
        await Assert.That(App.Pages.CountImageRequests(resolved)).IsEqualTo(1);
        await Assert.That((await photos.WaitUntilSettledAsync()).Width).IsEqualTo(1200);
    }

    [Test]
    public async Task A_recipe_with_a_photo_keeps_it_without_confirm_and_nothing_is_fetched()
    {
        var photos = await StartWithAPhotoAsync();
        var before = (await photos.ReadAsync()).Photo!;
        var blobs = photos.Blobs;
        var picture = ServePicture(GeneratedPictures.CreatePng(1200, 800));
        var page = ServePage(picture.AbsoluteUri);

        var byPicture = await CopyAsync(photos, picture);
        var byPage = await CopyAsync(photos, page, isPage: true);

        await Assert.That(byPicture.HasError<RecipeHasPhoto>()).IsTrue();
        await Assert.That(byPage.HasError<RecipeHasPhoto>()).IsTrue();
        await Assert.That(App.Pages.CountImageRequests(picture)).IsEqualTo(0);
        await Assert.That(App.Pages.CountPageRequests(page)).IsEqualTo(0);
        await AssertPhotoKeptAsync(photos, before, blobs);
    }

    [Test]
    public async Task With_confirm_the_new_photo_replaces_the_old_one_and_makes_no_recipe_version()
    {
        var photos = await StartWithAPhotoAsync();
        var before = (await photos.ReadAsync()).Photo!;

        var copied = await CopyAsync(
            photos,
            ServePicture(GeneratedPictures.CreatePng(200, 100)),
            confirm: true
        );

        await Assert.That(copied.IsSuccess).IsTrue();
        await Assert.That(copied.Value.Replaced).IsTrue();
        var ready = await photos.WaitUntilSettledAsync();
        await Assert.That(ready.Id).IsNotEqualTo(before.Id);
        await Assert.That(ready.Width).IsEqualTo(200);
        await Assert.That(await photos.WaitForBlobCountAsync(ready.Blobs.Count)).IsTrue();
        await Assert.That((await photos.ReadAsync()).Version).IsEqualTo(1);
    }

    [Test]
    public async Task A_photo_added_while_the_picture_is_fetched_is_not_replaced_without_confirm()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var address = ServePicture(GeneratedPictures.CreatePng(1200, 800));
        var release = App.Pages.HoldImage(address);
        var copying = CopyAsync(photos, address);
        await Eventually.MustHoldAsync(
            () => Task.FromResult(App.Pages.CountImageRequests(address) == 1),
            "the picture to be asked for"
        );

        await photos.AddAsync(GeneratedPictures.CreatePng(400, 300));
        var added = await photos.WaitUntilSettledAsync();
        var blobs = photos.Blobs;
        release();
        var copied = await copying;

        await Assert.That(copied.HasError<RecipeHasPhoto>()).IsTrue();
        await Assert.That(await photos.WaitForBlobCountAsync(blobs)).IsTrue();
        await AssertPhotoKeptAsync(photos, added, blobs);
    }

    [Test]
    public async Task Of_several_calls_at_once_without_confirm_one_sets_the_photo_and_the_others_replace_nothing()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var addresses = Enumerable
            .Range(0, 6)
            .Select(_ => ServePicture(GeneratedPictures.CreatePng(400, 300)))
            .ToArray();
        var releases = addresses.Select(App.Pages.HoldImage).ToArray();
        var copying = addresses.Select(a => CopyAsync(photos, a)).ToArray();
        await Eventually.MustHoldAsync(
            () => Task.FromResult(addresses.All(a => App.Pages.CountImageRequests(a) == 1)),
            "every picture to be asked for"
        );

        foreach (var release in releases)
            release();
        var copied = await Task.WhenAll(copying);

        await Assert.That(copied.Count(c => c.IsSuccess)).IsEqualTo(1);
        await Assert.That(copied.Count(c => c.HasError<RecipeHasPhoto>())).IsEqualTo(5);
        var ready = await photos.WaitUntilSettledAsync();
        await Assert.That(ready.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(await photos.WaitForBlobCountAsync(ready.Blobs.Count)).IsTrue();
    }

    [Test]
    public async Task Of_several_calls_at_once_with_confirm_the_last_photo_stays_and_no_file_is_left()
    {
        var photos = await StartWithAPhotoAsync();
        var addresses = Enumerable
            .Range(0, 4)
            .Select(_ => ServePicture(GeneratedPictures.CreatePng(400, 300)))
            .ToArray();

        var copied = await Task.WhenAll(addresses.Select(a => CopyAsync(photos, a, confirm: true)));

        await Assert.That(copied.All(c => c.IsSuccess && c.Value.Replaced)).IsTrue();
        var ready = await photos.WaitUntilSettledAsync();
        await Assert.That(await photos.WaitForBlobCountAsync(ready.Blobs.Count)).IsTrue();
    }

    [Test]
    [Arguments(ImportFailure.BlockedAddress, ImportImageFailure.BlockedAddress)]
    [Arguments(ImportFailure.BadStatus, ImportImageFailure.BadStatus)]
    [Arguments(ImportFailure.TooLarge, ImportImageFailure.TooLarge)]
    [Arguments(ImportFailure.TimedOut, ImportImageFailure.TimedOut)]
    [Arguments(ImportFailure.Unreachable, ImportImageFailure.Unreachable)]
    [Arguments(ImportFailure.NotAWebPage, ImportImageFailure.NotAnImage)]
    public async Task A_picture_the_fetcher_refuses_leaves_the_photo_as_it_was(
        ImportFailure refused,
        ImportImageFailure reason
    )
    {
        var photos = await StartWithAPhotoAsync();
        var before = (await photos.ReadAsync()).Photo!;
        var blobs = photos.Blobs;
        var address = App.Pages.CreateUrl("soup.jpg");
        App.Pages.RefuseImage(address, refused);

        var copied = await CopyAsync(photos, address, confirm: true);

        await Assert
            .That(copied.Errors.OfType<RecipePhotoNotCopied>().Single().Reason)
            .IsEqualTo(reason);
        await AssertPhotoKeptAsync(photos, before, blobs);
    }

    [Test]
    public async Task What_is_not_a_picture_of_a_taken_format_and_size_leaves_the_photo_as_it_was()
    {
        var photos = await StartWithAPhotoAsync();
        var before = (await photos.ReadAsync()).Photo!;
        var blobs = photos.Blobs;
        var avif = (
            await App.Images.WriteVariantsAsync(
                GeneratedPictures.CreatePng(300, 300),
                [new ImageVariantRequest(ImageVariantFormat.Avif, 300, 70)]
            )
        )
            .Value![0]
            .Content;
        (byte[] Content, ImportImageFailure Reason)[] refused =
        [
            ("A recipe, not a photograph."u8.ToArray(), ImportImageFailure.NotAnImage),
            (avif, ImportImageFailure.Unsupported),
            (HostileImages.CreateCompressiblePng(199, 150), ImportImageFailure.TooSmall),
            (GeneratedPictures.CreatePng(1200, 800)[..^4000], ImportImageFailure.NotAnImage),
        ];

        foreach (var (content, reason) in refused)
        {
            var copied = await CopyAsync(photos, ServePicture(content), confirm: true);

            await Assert
                .That(copied.Errors.OfType<RecipePhotoNotCopied>().Single().Reason)
                .IsEqualTo(reason);
        }
        await AssertPhotoKeptAsync(photos, before, blobs);
    }

    [Test]
    public async Task A_page_that_gives_no_photo_address_says_why_and_leaves_the_photo_as_it_was()
    {
        var photos = await StartWithAPhotoAsync();
        var before = (await photos.ReadAsync()).Photo!;
        var blobs = photos.Blobs;
        var noRecipe = App.Pages.CreateUrl("about");
        App.Pages.ServeHtml(noRecipe, "<html><body>About us.</body></html>");
        var missing = App.Pages.CreateUrl("gone");
        App.Pages.Refuse(missing, ImportFailure.BadStatus);
        (Uri Page, ImportFailure Reason)[] pages =
        [
            (noRecipe, ImportFailure.NothingReadable),
            (ServePage(null), ImportFailure.NothingReadable),
            (missing, ImportFailure.BadStatus),
        ];

        foreach (var (page, reason) in pages)
        {
            var copied = await CopyAsync(photos, page, isPage: true, confirm: true);

            await Assert
                .That(copied.Errors.OfType<RecipePhotoPageNotRead>().Single().Reason)
                .IsEqualTo(reason);
        }
        var unfetchable = await CopyAsync(
            photos,
            ServePage("https://cook@recipes.example/soup.jpg"),
            isPage: true,
            confirm: true
        );
        await Assert
            .That(unfetchable.Errors.OfType<RecipePhotoNotCopied>().Single().Reason)
            .IsEqualTo(ImportImageFailure.NotAnAddress);
        await AssertPhotoKeptAsync(photos, before, blobs);
    }

    [Test]
    public async Task An_address_that_is_not_http_or_https_is_refused()
    {
        var photos = await PhotoWorld.StartAsync(App);

        var copied = await CopyAsync(photos, new Uri("ftp://recipes.example/soup.jpg"));

        await Assert.That(copied.HasError<RecipePhotoAddressInvalid>()).IsTrue();
        await Assert.That(photos.Blobs).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_of_another_household_is_no_such_recipe_and_nothing_is_fetched()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var kim = await App.CreateHouseholdAsync();
        var address = ServePicture(GeneratedPictures.CreatePng(1200, 800));

        var copied = await CopyAsync(photos, address, confirm: true, caller: kim);

        await Assert.That(copied.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(App.Pages.CountImageRequests(address)).IsEqualTo(0);
        await Assert.That((await photos.ReadAsync()).Photo).IsNull();
    }

    [Test]
    public async Task At_the_storage_quota_the_photo_is_refused_and_nothing_is_fetched()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var household = photos.Sam.HouseholdId;
        await App.Send<Result>(new SetHouseholdStorageQuota(Guid.NewGuid(), household, 1));
        await App.UsePortAsync<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(
                household,
                new Blob(new byte[Mb], "application/octet-stream"),
                BlobKind.Photo
            )
        );
        var address = ServePicture(GeneratedPictures.CreatePng(1200, 800));

        var copied = await CopyAsync(photos, address);

        await Assert.That(copied.HasError<StorageQuotaReached>()).IsTrue();
        await Assert.That(App.Pages.CountImageRequests(address)).IsEqualTo(0);
        await Assert.That(photos.Blobs).IsEqualTo(1);
    }

    [Test]
    public async Task A_recipe_read_at_a_scale_carries_its_photo_when_it_has_one()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var read = new GetScaledRecipe(photos.Sam, photos.Recipe.Id);

        var before = await App.Send<Result<ScaledRecipe>>(read);
        var added = await photos.AddAsync(GeneratedPictures.CreatePng(400, 300));
        var after = await App.Send<Result<ScaledRecipe>>(read);

        await Assert.That(before.Value.Recipe.Photo).IsNull();
        await Assert.That(after.Value.Recipe.Photo!.Id).IsEqualTo(added.Value.Id);
    }
}
