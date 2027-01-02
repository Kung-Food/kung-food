using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Recipes;

/// <summary>Copies of every recipe of a household too large to be read at once.</summary>
public class ReadingEveryRecipeCopy
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Every_recipe_of_a_large_household_is_given_last_saved_first_then_by_id()
    {
        var sam = await App.CreateHouseholdAsync();
        var saved = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
        var together = Enumerable.Range(0, 201).Select(_ => Guid.NewGuid()).Order().ToList();
        var last = Guid.NewGuid();
        // Titles run against the ids, so that the order by id is not the order the list is read in.
        var recipes = together
            .Select((id, at) => CreateRecipe(id, $"Dish {900 - at}", saved))
            .Append(CreateRecipe(last, "Zucchini", saved.AddMinutes(1)))
            .ToList();
        await App.UsePortAsync<IRecipeRepository, int>(async repository =>
        {
            foreach (var recipe in recipes)
                await repository.AddAsync(sam.HouseholdId, recipe, sam.AccountId);
            return recipes.Count;
        });

        var copies = await App.Send<Result<IReadOnlyList<RecipeCopy>>>(new ListRecipeCopies(sam));

        await Assert
            .That(copies.Value.Select(c => c.Recipe.Id).ToList())
            .IsEquivalentTo(
                [last, .. together],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    private static Recipe CreateRecipe(Guid id, string title, DateTimeOffset savedAt) =>
        new(id, title, [], [], savedAt, savedAt, 1);
}
