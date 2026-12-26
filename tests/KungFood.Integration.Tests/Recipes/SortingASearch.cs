using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Recipes;

public class SortingASearch
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    [Arguments(RecipeSearchOrder.BestMatch, "Green lentil stew", "Red lentil soup")]
    [Arguments(RecipeSearchOrder.Title, "Apple", "Banana")]
    [Arguments(RecipeSearchOrder.TitleDescending, "Zucchini", "Yam")]
    [Arguments(RecipeSearchOrder.Newest, "Nori", "Mango")]
    [Arguments(RecipeSearchOrder.RecentlyEdited, "Quince", "Plum")]
    public async Task The_order_chooses_which_matches_the_limit_keeps(
        RecipeSearchOrder order,
        string first,
        string second
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var made = new Dictionary<string, Recipe>();
        foreach (
            var title in new[]
            {
                "Plum",
                "Quince",
                "Banana",
                "Apple",
                "Zucchini",
                "Yam",
                "Red lentil soup",
                "Green lentil stew",
                "Mango",
                "Nori",
            }
        )
        {
            App.Clock.Advance(TimeSpan.FromMinutes(1));
            made[title] = (
                await App.Send<Result<Recipe>>(
                    new CreateRecipe(
                        sam,
                        title,
                        [],
                        [new StepGroupInput(null, [new StepInput("Add a lentil.")])]
                    )
                )
            ).Value;
        }
        foreach (var title in new[] { "Plum", "Quince" })
        {
            App.Clock.Advance(TimeSpan.FromMinutes(1));
            await App.Send<Result<Recipe>>(
                new UpdateRecipe(
                    sam,
                    made[title].Id,
                    made[title].Version,
                    title,
                    [],
                    [new StepGroupInput(null, [new StepInput("Add a lentil.")])]
                )
            );
        }

        var found = await App.UsePortAsync<IRecipeRepository, IReadOnlyList<RecipeListing>>(
            recipes => recipes.SearchAsync(sam.HouseholdId, "lentil", 2, order: order)
        );

        await Assert
            .That(found.Select(r => r.Title))
            .IsEquivalentTo([first, second], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_list_and_a_search_say_when_each_recipe_was_last_saved_and_a_cookbook_does_not()
    {
        var sam = await App.CreateHouseholdAsync();
        var stew = await App.MakeRecipe(sam, "Lentil stew");
        var cookbook = await App.MakeCookbook(sam, "Sundays");
        await App.Add(sam, cookbook, stew);

        var listed = await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam));
        var searched = await App.Send<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(sam, "lentil")
        );
        var contents = await App.OpenCookbookAsync(sam, cookbook);

        await Assert.That(listed.Value.Single().UpdatedAt).IsNotNull();
        await Assert.That(searched.Value.Single().UpdatedAt).IsNotNull();
        await Assert.That(contents.Recipes.Single().UpdatedAt).IsNull();
    }
}
