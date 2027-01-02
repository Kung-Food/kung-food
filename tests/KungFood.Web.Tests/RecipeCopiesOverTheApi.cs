using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>
/// The stamps and copies endpoints with nothing behind them. What the query reads, and what changes a stamp on a real household, is tested
/// in KungFood.Integration.Tests/Recipes.
/// </summary>
public class RecipeCopiesOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly Guid Eater = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Root = $"/api/households/{Household}/recipes";

    [Test]
    public async Task The_stamps_are_a_200_of_each_recipes_id_and_stamp_in_the_order_answered()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var other = Guid.NewGuid();
        var copy = CreateCopy();
        site.Bus.WhenInvokedMessageOf<ListRecipeCopies>(q =>
                q.Caller.HouseholdId == Household
                && q.Caller.AccountId == Sam
                && q.RecipeIds is null
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<RecipeCopy>>([
                    copy,
                    copy with
                    {
                        Recipe = copy.Recipe with { Id = other },
                    },
                ])
            );

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/stamps");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var items = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert
            .That(items.Select(i => i.GetProperty("id").GetGuid()).ToList())
            .IsEquivalentTo([RecipeId, other], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert
            .That(items[0].EnumerateObject().Select(p => p.Name).ToList())
            .IsEquivalentTo(["id", "stamp"]);
        await Assert.That(items[0].GetProperty("stamp").GetString()).Matches("^[A-Za-z0-9_-]{22}$");
    }

    [Test]
    public async Task The_copies_are_a_200_of_each_recipe_its_item_and_a_stamp()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var second = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<ListRecipeCopies>()
            .RespondWith(Result.Ok<IReadOnlyList<RecipeCopy>>([CreateCopy()]));

        var response = await site.CreateClient(Sam)
            .GetAsync($"{Root}/copies?id={RecipeId}&id={second}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var item = (await response.Content.ReadFromJsonAsync<JsonElement>())[0];
        await Assert.That(item.GetProperty("id").GetGuid()).IsEqualTo(RecipeId);
        await Assert.That(item.GetProperty("stamp").GetString()!.Length).IsEqualTo(22);
        await Assert
            .That(item.GetProperty("recipe").GetProperty("title").GetString())
            .IsEqualTo("Toast");
        await Assert
            .That(item.GetProperty("listing").GetProperty("title").GetString())
            .IsEqualTo("Toast");
        await Assert
            .That(site.FindSent<ListRecipeCopies>()[0].RecipeIds!)
            .IsEquivalentTo([RecipeId, second], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Copies_of_no_recipe_ask_for_none_and_not_for_all()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListRecipeCopies>()
            .RespondWith(Result.Ok<IReadOnlyList<RecipeCopy>>([]));

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/copies");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(site.FindSent<ListRecipeCopies>()[0].RecipeIds!).IsEmpty();
    }

    [Test]
    public async Task Copies_of_something_that_is_not_an_id_are_a_400_and_ask_nothing_of_the_recipes()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/copies?id=toast");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(site.FindSent<ListRecipeCopies>()).IsEmpty();
    }

    [Test]
    public async Task The_stamp_changes_when_any_field_of_the_answer_does_and_only_then()
    {
        var copy = CreateCopy();
        var recipe = copy.Recipe;
        var listing = copy.Listing;
        var line = recipe.IngredientGroups[0].Lines[0];
        var step = recipe.StepGroups[0].Steps[0];
        var photo = recipe.Photo!;
        var weighed = line with { Quantity = Quantity.Exact(new Rational(100), Unit.Find("g")) };
        var bread = new Food("bread", "Bread", [], FoodCategory.Bread, FoodAisle.Bakery);
        RecipeCopy[] changed =
        [
            copy with
            {
                Recipe = recipe with { Title = "Bread" },
            },
            copy with
            {
                Recipe = recipe with { CreatedAt = Day.AddSeconds(1) },
            },
            copy with
            {
                Recipe = recipe with { UpdatedAt = Day.AddSeconds(1) },
            },
            copy with
            {
                Recipe = recipe with { Version = 2 },
            },
            copy with
            {
                Recipe = recipe with
                {
                    IngredientGroups =
                    [
                        recipe.IngredientGroups[0] with
                        {
                            Lines = [line with { Note = "soft" }],
                        },
                    ],
                },
            },
            copy with
            {
                Recipe = recipe with
                {
                    StepGroups =
                    [
                        recipe.StepGroups[0] with
                        {
                            Steps = [step with { Text = "Toast it well." }],
                        },
                    ],
                },
            },
            copy with
            {
                Recipe = recipe with { Photo = photo with { Placeholder = "other" } },
            },
            copy with
            {
                Recipe = recipe with { Yield = new RecipeYield(new Rational(3), null, null) },
            },
            copy with
            {
                Recipe = recipe with { PrepMinutes = 5 },
            },
            copy with
            {
                Recipe = recipe with { CookMinutes = 5 },
            },
            copy with
            {
                Recipe = recipe with { TotalMinutes = 5 },
            },
            copy with
            {
                Recipe = recipe with { Notes = ["Butter it."] },
            },
            copy with
            {
                Recipe = recipe with { Tags = ["Lunch"] },
            },
            copy with
            {
                Recipe = recipe with
                {
                    CookLog = new CookLogSummary(new(2026, 12, 2), 1, [], null),
                },
            },
            copy with
            {
                Recipe = recipe with
                {
                    FoodConflicts =
                    [
                        new RecipeFoodConflict(
                            Eater,
                            "Kim",
                            "bread",
                            "Bread",
                            FoodExclusionKind.Avoids,
                            [line.Id]
                        ),
                    ],
                },
            },
            ChangeLine(copy, line with { Food = "bread" }),
            ChangeLine(copy, line with { SubRecipeId = Eater, SubRecipeTitle = "Dough" }),
            ChangeLine(copy, line with { SubRecipeId = Eater, SubRecipeTitle = "Starter" }),
            ChangeLine(copy, weighed with { KnownFood = bread }),
            ChangeLine(
                copy,
                weighed with
                {
                    KnownFood = bread with
                    {
                        Nutrients = new FoodNutrients(Calories: new Rational(250)),
                    },
                }
            ),
            copy with
            {
                Recipe = recipe with
                {
                    Provenance = new RecipeProvenance(
                        new Uri("https://example.test/toast"),
                        ExtractionSource.JsonLd,
                        null,
                        Day,
                        1
                    ),
                },
            },
            copy with
            {
                Recipe = recipe with
                {
                    CopiedFrom = new CopiedFrom("The Bakers", Eater, Eater, 1, Day),
                },
            },
            copy with
            {
                Listing = listing with { CreatedAt = Day.AddSeconds(1) },
            },
            copy with
            {
                Listing = listing with { Title = "Bread" },
            },
            copy with
            {
                Listing = listing with { Tags = ["Lunch"] },
            },
            copy with
            {
                Listing = listing with { Photo = photo with { Placeholder = "other" } },
            },
            copy with
            {
                Listing = listing with { LastCookedOn = new(2026, 12, 2) },
            },
            copy with
            {
                Listing = listing with { TotalMinutes = 5 },
            },
            copy with
            {
                Listing = listing with
                {
                    Verdicts = [new ListedVerdict(Eater, "Kim", Verdict.Liked, new(2026, 12, 2))],
                },
            },
            copy with
            {
                Listing = listing with { CookbookIds = [Eater] },
            },
            copy with
            {
                Listing = listing with { UpdatedAt = Day.AddSeconds(1) },
            },
            copy with
            {
                Listing = listing with { LastViewedAt = Day },
            },
        ];

        var stamps = await ReadStampsAsync([copy, copy, .. changed]);

        await Assert.That(stamps[1]).IsEqualTo(stamps[0]);
        await Assert.That(stamps.Skip(1).Distinct().Count()).IsEqualTo(changed.Length + 1);
    }

    private static RecipeCopy ChangeLine(RecipeCopy copy, IngredientLine line) =>
        copy with
        {
            Recipe = copy.Recipe with
            {
                IngredientGroups = [copy.Recipe.IngredientGroups[0] with { Lines = [line] }],
            },
        };

    private static async Task<List<string>> ReadStampsAsync(IReadOnlyList<RecipeCopy> copies)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListRecipeCopies>().RespondWith(Result.Ok(copies));

        var stamps = await site.CreateClient(Sam).GetFromJsonAsync<JsonElement>($"{Root}/stamps");

        return [.. stamps.EnumerateArray().Select(s => s.GetProperty("stamp").GetString()!)];
    }

    private static RecipeCopy CreateCopy()
    {
        var line = new IngredientLine(Guid.NewGuid(), "2 slices bread", null, null, null);
        var photo = new RecipePhoto(
            Guid.NewGuid(),
            RecipeId,
            new BlobId(Guid.NewGuid()),
            ImageFormat.Jpeg,
            800,
            600,
            RecipePhotoState.Ready,
            Sam,
            Day
        );
        var recipe = new Recipe(
            RecipeId,
            "Toast",
            [new IngredientGroup(Guid.NewGuid(), null, [line])],
            [new StepGroup(Guid.NewGuid(), null, [new Step(Guid.NewGuid(), "Toast it.", [])])],
            Day,
            Day,
            1
        )
        {
            Photo = photo,
        };
        return new RecipeCopy(
            recipe,
            new RecipeListing(RecipeId, "Toast", Day, photo, UpdatedAt: Day)
        );
    }
}
