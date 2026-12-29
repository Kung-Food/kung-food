using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Pantry;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Foods;
using KungFood.Domain.Models;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Models;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Pantry;

/// <summary>Compares recipes with the pantry: what is there, what a cook uses and what could stand in.</summary>
[WolverineHandler]
public static class PantryFitHandlers
{
    public static async Task<Result<PantryRecipeFits>> Handle(
        ListRecipePantryFits query,
        IPantryRepository pantry,
        IRecipeRepository recipes,
        IEaterRepository eaters,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var stocked = await pantry.GetAsync(query.Caller.HouseholdId, cancellationToken);
        var onHand = PantryRules.FindOnHandFoods(stocked);
        if (onHand.Count == 0)
            return Result.Ok(PantryRecipeFits.NotStocked);
        return Result.Ok(
            PantryRecipeFits.AssessRecipes(
                await recipes.ListIngredientLinesAsync(query.Caller.HouseholdId, cancellationToken),
                await foods.GetAsync(cancellationToken),
                onHand,
                PantryRules.FindOutOfStockFoods(stocked),
                Substitutes.Curated.Without(
                    await ListExcludedFoodsAsync(
                        query.Caller.HouseholdId,
                        eaters,
                        cancellationToken
                    )
                ),
                PantryRules.FindDueSoonFoods(stocked, query.Today),
                PantryRules.FindOnHandOwnKeys(stocked)
            )
        );
    }

    public static async Task<Result<RecipePantryFit>> Handle(
        GetRecipePantryFit query,
        IPantryRepository pantry,
        IRecipeRepository recipes,
        IEaterRepository eaters,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (
            await recipes.FindAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            is not { } recipe
        )
            return Result.Fail<RecipePantryFit>(new NoSuchRecipe());
        var stocked = await pantry.GetAsync(query.Caller.HouseholdId, cancellationToken);
        var onHand = PantryRules.FindOnHandFoods(stocked);
        if (onHand.Count == 0)
            return Result.Ok(RecipePantryFit.NotStocked);
        var excluded = await ListExcludedFoodsAsync(
            query.Caller.HouseholdId,
            eaters,
            cancellationToken
        );
        var substitutes = Substitutes.Curated.Without(excluded);
        var similar = SimilarFoods.Curated.Without(excluded);
        return Result.Ok(
            RecipePantryFit.AssessRecipe(
                recipe
                    .IngredientGroups.SelectMany(g => g.Lines)
                    .Select(l => new RecipeLineText(recipe.Id, l.Id, l.Text, l.Food)),
                await foods.GetAsync(cancellationToken),
                onHand,
                PantryRules.FindOutOfStockFoods(stocked),
                substitutes,
                similar,
                PantryRules.FindDueSoonFoods(stocked, query.Today),
                PantryRules.FindOnHandOwnKeys(stocked),
                PantryRules.FindLowFoods(stocked)
            )
        );
    }

    public static async Task<Result<IReadOnlyList<PantryStockRecipe>>> Handle(
        ListRecipesUsingPantryStock query,
        IPantryRepository pantry,
        IRecipeRepository recipes,
        IEaterRepository eaters,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var household = query.Caller.HouseholdId;
        var stocked = await pantry.GetAsync(household, cancellationToken);
        if (PantryRules.FindStock(stocked, query.StockId) is not { } stock)
            return Result.Fail<IReadOnlyList<PantryStockRecipe>>(new NoSuchPantryStock());
        return Result.Ok(
            PantryStockRecipes.ChooseRecipes(
                stock,
                stocked,
                await recipes.ListIngredientLinesAsync(household, cancellationToken),
                await recipes.ListAsync(household, cancellationToken: cancellationToken),
                await foods.GetAsync(cancellationToken),
                Substitutes.Curated.Without(
                    await ListExcludedFoodsAsync(household, eaters, cancellationToken)
                )
            )
        );
    }

    public static async Task<Result<PantryUseProposal>> Handle(
        GetRecipePantryUse query,
        IPantryRepository pantry,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (
            await recipes.FindAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            is not { } recipe
        )
            return Result.Fail<PantryUseProposal>(new NoSuchRecipe());
        if (CookLogRules.ParseScale(query.ScaleNumerator, query.ScaleDenominator) is not { } scale)
            return Result.Fail<PantryUseProposal>(
                new CookLogScaleInvalid(CookLogRules.ScalePartMax)
            );

        return Result.Ok(
            PantryUseProposal.Propose(
                recipe.IngredientGroups.SelectMany(g => g.Lines),
                scale,
                await pantry.GetAsync(query.Caller.HouseholdId, cancellationToken),
                await foods.GetAsync(cancellationToken)
            )
        );
    }

    private static async Task<IReadOnlySet<string>> ListExcludedFoodsAsync(
        Guid householdId,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    ) =>
        (await eaters.ListAsync(householdId, cancellationToken))
            .SelectMany(e => e.FoodExclusions)
            .Select(x => x.FoodId)
            .ToHashSet();

    public static async Task<Result<IReadOnlyList<SubstituteSuggestion>>> Handle(
        SuggestRecipeSubstitutes query,
        IPantryRepository pantry,
        IRecipeRepository recipes,
        IEaterRepository eaters,
        IFoodCatalogue foods,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        if (
            await recipes.FindAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            is not { } recipe
        )
            return Result.Fail<IReadOnlyList<SubstituteSuggestion>>(new NoSuchRecipe());

        var stocked = await pantry.GetAsync(query.Caller.HouseholdId, cancellationToken);
        var excluded = await ListExcludedFoodsAsync(
            query.Caller.HouseholdId,
            eaters,
            cancellationToken
        );
        var catalogue = await foods.GetAsync(cancellationToken);
        var onHand = PantryRules.FindOnHandFoods(stocked);
        var lines = recipe
            .IngredientGroups.SelectMany(g => g.Lines)
            .Select(l => new RecipeLineText(recipe.Id, l.Id, l.Text, l.Food))
            .ToList();
        var fit = RecipePantryFit.AssessRecipe(
            lines,
            catalogue,
            onHand,
            PantryRules.FindOutOfStockFoods(stocked),
            Substitutes.Curated.Without(excluded),
            SimilarFoods.None,
            new Dictionary<string, DateOnly>(),
            PantryRules.FindOnHandOwnKeys(stocked)
        );
        var toBuy = SubstituteSuggestions.SelectLinesToBuy(lines, fit, catalogue);
        var usable = onHand.Where(id => !excluded.Contains(id)).ToHashSet();
        List<string> names =
        [
            .. usable
                .Select(catalogue.Find)
                .OfType<Food>()
                .Select(f => f.Name)
                .Order(StringComparer.Ordinal),
        ];
        if (toBuy.Count == 0 || names.Count == 0)
            return Result.Ok<IReadOnlyList<SubstituteSuggestion>>([]);

        var asked = await models.AskAsync<SubstituteSuggestionAnswer>(
            query.Caller,
            ModelCapability.SuggestSubstitutes,
            SubstitutePrompt.Instructions,
            SubstitutePrompt.BuildInput(recipe, toBuy, names),
            cancellationToken
        );
        return asked.IsFailed
            ? asked.ToResult<IReadOnlyList<SubstituteSuggestion>>()
            : Result.Ok(SubstituteSuggestions.Read(asked.Value.Value, toBuy, usable, catalogue));
    }
}
