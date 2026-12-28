using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.PublicCookbooks;
using KungFood.Application.PublicRecipes;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.CookLog;
using KungFood.Domain.Imports;
using KungFood.Domain.PublicPages;
using KungFood.Domain.PublicRecipes;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;

namespace KungFood.Integration.Tests.PublicRecipes;

/// <summary>Reading a published recipe signed in nowhere; scenario numbers are issue 650.</summary>
public class ReadingALinkedRecipe
{
    private const string Origin = "https://kung.example";

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<PublicRecipePage>> ReadLinkedRecipeAsync(string? token) =>
        App.Send<Result<PublicRecipePage>>(new ReadLinkedRecipe(token, Origin));

    private Task<Result<Blob>> ReadLinkedPhotoAsync(string? token, string variant) =>
        App.Send<Result<Blob>>(new ReadLinkedRecipePhotoImage(token, variant));

    [Test]
    public async Task Five_The_page_shows_the_recipe_as_it_is_now_and_names_no_cookbook()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var (recipe, link) = await App.PublishRecipeAsync(a, "Pie");

        var before = (await ReadLinkedRecipeAsync(link.Token)).Value;
        await App.Send<Result<Recipe>>(new UpdateRecipe(a, recipe.Id, 1, "Apple pie", [], []));
        var after = (await ReadLinkedRecipeAsync(link.Token)).Value;

        await Assert.That(before.CookbookName).IsNull();
        await Assert.That(before.Recipe.Title).IsEqualTo("Pie");
        await Assert.That(after.Recipe.Title).IsEqualTo("Apple pie");
    }

    [Test]
    public async Task Six_The_recipe_has_no_tags_cook_log_or_file_name_in_it_or_in_its_json_ld()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var recipe = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    a,
                    "Pancakes",
                    [
                        new IngredientGroupInput(
                            "Batter",
                            [new IngredientLineInput("1 cup flour", 1, 1, "cup", "flour", null)]
                        ),
                    ],
                    [new StepGroupInput(null, [new StepInput("Whisk.")])],
                    Facts: new RecipeFactsInput(Notes: ["Good cold."], Tags: ["breakfast"]),
                    Provenance: new RecipeProvenance(
                        null,
                        ExtractionSource.DocumentText,
                        null,
                        DateTimeOffset.UtcNow,
                        1,
                        FileName: "old-book.pdf"
                    )
                )
            )
        ).Value;
        await App.Send<Result<CookLogEntry>>(
            new RecordCookLogEntry(
                a,
                recipe.Id,
                new CookLogEntryInput(new DateOnly(2026, 12, 8), 1, 1, "Burnt the first.", [])
            )
        );
        var link = (
            await App.Send<Result<PublicRecipeLink>>(new TurnOnPublicRecipeLink(a, recipe.Id))
        ).Value;

        var page = (await ReadLinkedRecipeAsync(link.Token)).Value;

        await Assert.That(page.Recipe.Tags).IsEmpty();
        await Assert.That(page.Recipe.CookLog).IsNull();
        await Assert.That(page.Recipe.Provenance).IsNull();
        await Assert.That(page.Recipe.Notes).IsEquivalentTo(["Good cold."]);
        foreach (
            var leaked in new[]
            {
                "old-book",
                "breakfast",
                "kungFood",
                "Burnt",
                recipe.Id.ToString(),
            }
        )
            await Assert.That(page.JsonLd).DoesNotContain(leaked);
        await Assert.That(page.JsonLd).Contains("1 cup flour");
    }

    [Test]
    public async Task Three_A_ready_photo_is_shown_and_read_under_the_page_until_it_is_turned_off()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var (recipe, link) = await App.PublishRecipeAsync(a, "Pie");
        await App.Send<Result<RecipePhoto>>(
            new AddRecipePhoto(a, recipe.Id, GeneratedPictures.CreatePng(720, 510))
        );
        await Eventually.MustHoldAsync(
            async () =>
                (await App.Send<Result<Recipe>>(new GetRecipe(a, recipe.Id))).Value.Photo
                    is { State: RecipePhotoState.Ready },
            "the photo to be made"
        );

        var page = (await ReadLinkedRecipeAsync(link.Token)).Value;
        var variant = PublicPhotoRules.FindPreviewVariant(page.Recipe.Photo)!;
        var image = await ReadLinkedPhotoAsync(link.Token, variant.Name);
        var missing = await ReadLinkedPhotoAsync(link.Token, "999.webp");
        await App.Send<Result>(new TurnOffPublicRecipeLink(a, recipe.Id));
        var off = await ReadLinkedPhotoAsync(link.Token, variant.Name);

        await Assert.That(image.Value.ContentType).IsEqualTo("image/webp");
        await Assert.That(missing.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert.That(off.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert
            .That(page.JsonLd)
            .Contains(
                $"\"image\": \"{Origin}{PublicPhotoRules.BuildPhotoPath(PublicRecipeRules.BuildRecipePath(link.Token), page.Recipe.Photo!, variant)}\""
            );
    }

    [Test]
    public async Task A_photo_that_is_not_ready_is_left_off_the_page()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var (recipe, link) = await App.PublishRecipeAsync(a, "Soup");
        var broken = GeneratedPictures.CreatePng(330, 330);
        App.Images.GetScript(broken).VariantRefusal = KungFood.Domain.Images.ImageRefusal.Damaged;
        await App.Send<Result<RecipePhoto>>(new AddRecipePhoto(a, recipe.Id, broken));
        await Eventually.MustHoldAsync(
            async () =>
                (await App.Send<Result<Recipe>>(new GetRecipe(a, recipe.Id))).Value.Photo
                    is { State: RecipePhotoState.Failed },
            "the photo to fail"
        );

        var page = (await ReadLinkedRecipeAsync(link.Token)).Value;
        var photo = await ReadLinkedPhotoAsync(link.Token, "320.webp");

        await Assert.That(page.Recipe.Photo).IsNull();
        await Assert.That(photo.HasError<NoSuchPublicPage>()).IsTrue();
    }

    [Test]
    public async Task A_token_no_link_has_or_that_is_not_shaped_like_one_is_not_found_for_every_message()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var (_, link) = await App.PublishRecipeAsync(a, "Pie");

        foreach (
            var token in new[]
            {
                PublicRecipeRules.GenerateToken(),
                "x",
                "",
                null,
                new string('a', 44),
                link.Token[..42] + "!",
            }
        )
        {
            await Assert
                .That((await ReadLinkedRecipeAsync(token)).HasError<NoSuchPublicPage>())
                .IsTrue();
            await Assert
                .That((await ReadLinkedPhotoAsync(token, "320.webp")).HasError<NoSuchPublicPage>())
                .IsTrue();
        }
    }
}
