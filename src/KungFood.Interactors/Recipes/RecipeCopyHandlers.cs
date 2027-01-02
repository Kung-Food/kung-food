using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Eaters;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Recipes;

/// <summary>Reads many recipes at once, for a client that keeps copies of them.</summary>
[WolverineHandler]
public static class RecipeCopyHandlers
{
    private const int RecipesPerRead = 200;

    public static async Task<Result<IReadOnlyList<RecipeCopy>>> Handle(
        ListRecipeCopies query,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        ICookbookRepository cookbooks,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeViewRepository views,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        var asked = query.RecipeIds?.Distinct().ToList();
        if (asked is { Count: > RecipeRules.CopiesMax })
            return Result.Fail<IReadOnlyList<RecipeCopy>>(new TooManyRecipeCopies());
        if (asked is { Count: 0 })
            return Result.Ok<IReadOnlyList<RecipeCopy>>([]);

        var all = await recipes.ListAsync(householdId, cancellationToken: cancellationToken);
        var byId = all.ToDictionary(r => r.Id);
        IReadOnlyList<RecipeListing> wanted = asked is null
            ? [.. all.OrderByDescending(r => r.UpdatedAt).ThenBy(r => r.Id)]
            : [.. asked.Select(byId.GetValueOrDefault).OfType<RecipeListing>()];
        if (wanted.Count == 0)
            return Result.Ok<IReadOnlyList<RecipeCopy>>([]);

        var ids = wanted.Select(r => r.Id).ToList();
        var found = new Dictionary<Guid, Recipe>(ids.Count);
        foreach (var chunk in ids.Chunk(RecipesPerRead))
        foreach (var recipe in await recipes.ListByIdsAsync(householdId, chunk, cancellationToken))
            found.Add(recipe.Id, recipe);

        var linked = await recipes.ListTitlesAndYieldsAsync(
            householdId,
            [.. found.Values.SelectMany(SubRecipes.ListUsedRecipeIds).Distinct()],
            cancellationToken
        );
        var roster = await EaterRoster.ReadAsync(
            householdId,
            households,
            eaters,
            cancellationToken
        );
        var foodsToCheck = await RecipeFoodsToCheck.ReadAsync(
            householdId,
            roster,
            ids,
            recipes,
            foods,
            cancellationToken
        );
        var catalogue = await foods.GetAsync(cancellationToken);
        var household = await weights.ListAsync(householdId, cancellationToken);
        var byRecipe = (await photos.ListAsync(householdId, cancellationToken)).ToDictionary(p =>
            p.RecipeId
        );
        var cooks = (
            await cookLog.ListByRecipeIdsAsync(householdId, ids, cancellationToken)
        ).ToLookup(e => e.RecipeId);
        var listings = await RecipeListingDetails.AddDetailsAsync(
            query.Caller,
            wanted,
            byRecipe,
            roster,
            cookLog,
            cookbooks,
            views,
            cancellationToken
        );

        return Result.Ok<IReadOnlyList<RecipeCopy>>([
            .. listings
                .Where(l => found.ContainsKey(l.Id))
                .Select(l => new RecipeCopy(
                    RecipeReading.ComposePageRecipe(
                        SubRecipes.WithLinked(found[l.Id], linked),
                        catalogue,
                        roster,
                        household,
                        foodsToCheck.GetValueOrDefault(l.Id, []),
                        byRecipe.GetValueOrDefault(l.Id),
                        cooks[l.Id]
                    ),
                    l
                )),
        ]);
    }
}
