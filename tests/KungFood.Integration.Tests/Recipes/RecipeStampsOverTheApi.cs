using System.Net;
using System.Text.Json;
using KungFood.Integration.Tests.Passkeys;

namespace KungFood.Integration.Tests.Recipes;

/// <summary>
/// The stamps and copies of recipes over the real API. The stamp is made at the HTTP edge, so nothing below it can tell what changes it.
/// </summary>
[NotInParallel(nameof(RecipeStampsOverTheApi))]
public class RecipeStampsOverTheApi
{
    [ClassDataSource<StampedKitchen>(Shared = SharedType.PerClass)]
    public required StampedKitchen Kitchen { get; init; }

    [Test]
    public async Task Stamps_read_again_are_the_same_when_nothing_changed()
    {
        var pasta = (await Kitchen.ReadCopiesAsync(Kitchen.Pasta))[0];
        var first = await Kitchen.ReadStampsAsync();

        var second = await Kitchen.ReadStampsAsync();

        await Assert
            .That(second)
            .IsEquivalentTo(first, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        var recipe = pasta.GetProperty("recipe");
        var listing = pasta.GetProperty("listing");
        foreach (
            var list in new[]
            {
                recipe.GetProperty("ingredientGroups"),
                recipe.GetProperty("stepGroups"),
                recipe.GetProperty("stepGroups")[0].GetProperty("steps")[0].GetProperty("links"),
                recipe.GetProperty("tags"),
                recipe.GetProperty("notes"),
                recipe.GetProperty("foodConflicts"),
                recipe.GetProperty("cookLog").GetProperty("verdicts"),
                recipe.GetProperty("nutrition").GetProperty("notCounted"),
                recipe.GetProperty("photo").GetProperty("variants"),
                listing.GetProperty("verdicts"),
                listing.GetProperty("cookbookIds"),
            }
        )
            await Assert.That(list.GetArrayLength()).IsGreaterThan(1);
    }

    [Test]
    public async Task The_cookbooks_of_a_listed_recipe_come_by_id()
    {
        var pasta = (await Kitchen.ReadCopiesAsync(Kitchen.Pasta))[0];

        var ids = pasta
            .GetProperty("listing")
            .GetProperty("cookbookIds")
            .EnumerateArray()
            .Select(id => id.GetString())
            .ToList();

        await Assert
            .That(ids)
            .IsEquivalentTo(
                ids.Order(StringComparer.Ordinal).ToList(),
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_saved_recipe_gets_another_stamp_and_the_others_keep_theirs()
    {
        var before = await Kitchen.ReadStampsAsync();

        await Kitchen.RenameRecipeAsync(Kitchen.Bread, "Brown bread");

        await AssertOnlyTheseDifferAsync(before, await Kitchen.ReadStampsAsync(), Kitchen.Bread);
    }

    [Test]
    public async Task A_recipe_whose_photo_becomes_ready_gets_another_stamp()
    {
        var before = await Kitchen.ReadStampsAsync();

        await Kitchen.AddPhotoAsync(Kitchen.Salad);

        await AssertOnlyTheseDifferAsync(before, await Kitchen.ReadStampsAsync(), Kitchen.Salad);
    }

    [Test]
    public async Task A_cooked_recipe_gets_another_stamp()
    {
        var before = await Kitchen.ReadStampsAsync();

        await Kitchen.CookAsync(Kitchen.Bread, "2026-12-20");

        await AssertOnlyTheseDifferAsync(before, await Kitchen.ReadStampsAsync(), Kitchen.Bread);
    }

    [Test]
    public async Task A_recipe_put_in_a_cookbook_gets_another_stamp()
    {
        var cookbook = await Kitchen.CreateCookbookAsync("Lunches");
        var before = await Kitchen.ReadStampsAsync();

        await Kitchen.PutInCookbookAsync(cookbook, Kitchen.Salad);

        await AssertOnlyTheseDifferAsync(before, await Kitchen.ReadStampsAsync(), Kitchen.Salad);
    }

    [Test]
    [Arguments("butter", new[] { "Toast" })]
    [Arguments("tomato", new[] { "Sauce", "Pasta" })]
    public async Task An_allergy_changes_the_stamps_of_the_recipes_with_that_food_in_them_or_linked(
        string food,
        string[] changed
    )
    {
        var eater = await Kitchen.AddEaterAsync($"Eats no {food}");
        var before = await Kitchen.ReadStampsAsync();

        await Kitchen.SetAllergyAsync(eater, food);

        await AssertOnlyTheseDifferAsync(
            before,
            await Kitchen.ReadStampsAsync(),
            [.. changed.Select(FindRecipe)]
        );
    }

    [Test]
    public async Task A_household_weight_changes_the_stamps_of_the_recipes_with_that_food()
    {
        var before = await Kitchen.ReadStampsAsync();

        await StampedKitchen.ReadAsync(
            await Kitchen.Sam.Put(
                $"{Kitchen.Path}/foods/egg/weights",
                new { measure = "large", grams = "61" }
            )
        );

        await AssertOnlyTheseDifferAsync(before, await Kitchen.ReadStampsAsync(), Kitchen.Pancakes);
    }

    [Test]
    public async Task A_linked_recipes_new_title_changes_the_stamp_of_the_recipe_that_links_to_it()
    {
        var before = await Kitchen.ReadStampsAsync();

        await Kitchen.RenameRecipeAsync(Kitchen.Sauce, "Red sauce");

        await AssertOnlyTheseDifferAsync(
            before,
            await Kitchen.ReadStampsAsync(),
            Kitchen.Sauce,
            Kitchen.Pasta
        );
    }

    [Test]
    public async Task Opening_a_recipe_changes_its_stamp_for_that_member_only()
    {
        var sams = await Kitchen.ReadStampsAsync();
        var alexs = await Kitchen.ReadStampsAsync(Kitchen.Alex);

        await StampedKitchen.ReadAsync(
            await Kitchen.Sam.Put($"{Kitchen.Path}/recipes/{Kitchen.Toast}/view")
        );

        await AssertOnlyTheseDifferAsync(sams, await Kitchen.ReadStampsAsync(), Kitchen.Toast);
        await AssertOnlyTheseDifferAsync(alexs, await Kitchen.ReadStampsAsync(Kitchen.Alex));
    }

    [Test]
    public async Task A_deleted_recipe_has_no_stamp_and_no_copy()
    {
        var gone = await Kitchen.CreateRecipeAsync("Gone soon", ["1 lettuce"]);
        var before = await Kitchen.ReadStampsAsync();

        await StampedKitchen.ReadAsync(await Kitchen.Sam.Delete($"{Kitchen.Path}/recipes/{gone}"));
        var after = await Kitchen.ReadStampsAsync();
        var copies = await Kitchen.ReadCopiesAsync(gone);

        await Assert
            .That(after)
            .IsEquivalentTo(
                before.Where(s => s.Id != gone).ToList(),
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert.That(copies).IsEmpty();
    }

    [Test]
    public async Task A_copy_says_what_the_recipe_and_its_item_in_the_list_say()
    {
        var copy = (await Kitchen.ReadCopiesAsync(Kitchen.Pasta))[0];

        var recipe = await StampedKitchen.ReadAsync(
            await Kitchen.Sam.Get($"{Kitchen.Path}/recipes/{Kitchen.Pasta}")
        );
        var listed = await StampedKitchen.ReadAsync(
            await Kitchen.Sam.Get($"{Kitchen.Path}/recipes")
        );
        var item = listed
            .EnumerateArray()
            .Single(r => r.GetProperty("id").GetGuid() == Kitchen.Pasta);

        await Assert.That(copy.GetProperty("id").GetGuid()).IsEqualTo(Kitchen.Pasta);
        await Assert.That(copy.GetProperty("recipe").GetRawText()).IsEqualTo(recipe.GetRawText());
        await Assert.That(copy.GetProperty("listing").GetRawText()).IsEqualTo(item.GetRawText());
    }

    [Test]
    public async Task The_stamp_of_a_copy_is_the_one_in_the_list_of_stamps()
    {
        var stamps = await Kitchen.ReadStampsAsync();

        var copies = await Kitchen.ReadCopiesAsync([.. stamps.Select(s => s.Id)]);

        await Assert
            .That(copies.Select(ReadStamp).ToList())
            .IsEquivalentTo(stamps, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Stamps_come_last_saved_first_and_copies_in_the_order_asked_each_once()
    {
        var older = await Kitchen.CreateRecipeAsync("Older", ["1 lettuce"]);
        var newer = await Kitchen.CreateRecipeAsync("Newer", ["1 lettuce"]);
        await Kitchen.RenameRecipeAsync(older, "Older, saved last");

        var stamps = await Kitchen.ReadStampsAsync();
        var copies = await Kitchen.ReadCopiesAsync(newer, older, newer);

        await Assert
            .That(stamps.Take(2).Select(s => s.Id).ToList())
            .IsEquivalentTo([older, newer], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert
            .That(copies.Select(c => c.GetProperty("id").GetGuid()).ToList())
            .IsEquivalentTo([newer, older], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Another_households_recipe_is_in_neither_the_stamps_nor_the_copies()
    {
        using var stranger = Kitchen.System.CreateBrowser();
        await BrowserAccounts.RegisterWithPasskeyAsync(stranger, "Jo");
        var household = await BrowserAccounts.GetHouseholdIdAsync(stranger);
        var theirs = (
            await StampedKitchen.ReadAsync(
                await stranger.Post(
                    $"/api/households/{household}/recipes",
                    new
                    {
                        title = "Theirs",
                        ingredientGroups = new[]
                        {
                            new { lines = new[] { new { text = "1 lettuce" } } },
                        },
                        stepGroups = new[] { new { steps = new[] { new { text = "Wash." } } } },
                    }
                )
            )
        )
            .GetProperty("id")
            .GetGuid();

        var stamps = await Kitchen.ReadStampsAsync();
        var copies = await Kitchen.ReadCopiesAsync(theirs, Kitchen.Toast);

        await Assert.That(stamps.Select(s => s.Id)).DoesNotContain(theirs);
        await Assert
            .That(copies.Select(c => c.GetProperty("id").GetGuid()).ToList())
            .IsEquivalentTo([Kitchen.Toast]);
    }

    [Test]
    public async Task Copies_of_more_than_fifty_different_recipes_are_refused()
    {
        var fifty = Enumerable.Range(0, 50).Select(_ => Guid.NewGuid()).ToList();

        var repeated = await Kitchen.Sam.Get(BuildCopiesPath([.. fifty, fifty[0]]));
        var over = await Kitchen.Sam.Get(BuildCopiesPath([.. fifty, Guid.NewGuid()]));

        await Assert.That(repeated.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(over.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await over.Content.ReadAsStringAsync())
            .Contains("urn:kungfood:problem:recipe-copies-too-many");
    }

    private string BuildCopiesPath(IReadOnlyList<Guid> ids) =>
        $"{Kitchen.Path}/recipes/copies?{string.Join('&', ids.Select(id => $"id={id}"))}";

    private Guid FindRecipe(string title) =>
        title switch
        {
            "Toast" => Kitchen.Toast,
            "Sauce" => Kitchen.Sauce,
            _ => Kitchen.Pasta,
        };

    private static (Guid Id, string Stamp) ReadStamp(JsonElement copy) =>
        (copy.GetProperty("id").GetGuid(), copy.GetProperty("stamp").GetString()!);

    private static async Task AssertOnlyTheseDifferAsync(
        IReadOnlyList<(Guid Id, string Stamp)> before,
        IReadOnlyList<(Guid Id, string Stamp)> after,
        params Guid[] changed
    )
    {
        var was = before.ToDictionary(s => s.Id, s => s.Stamp);
        await Assert.That(after.Select(s => s.Id)).IsEquivalentTo(was.Keys);
        await Assert
            .That(after.Where(s => s.Stamp != was[s.Id]).Select(s => s.Id).ToList())
            .IsEquivalentTo(changed);
    }
}
