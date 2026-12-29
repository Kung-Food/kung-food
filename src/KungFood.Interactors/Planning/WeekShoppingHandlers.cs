using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Foods;
using KungFood.Domain.Live;
using KungFood.Domain.Pantry;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Domain.Shopping;
using KungFood.Interactors.Shopping;
using KungFood.Kitchen;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Planning;

/// <summary>Puts the recipes of a week's meals on the shopping list, and previews that.</summary>
[WolverineHandler]
public static class WeekShoppingHandlers
{
    public static async Task<Result<WeekAddedToShoppingList>> Handle(
        AddWeekToShoppingList command,
        IWeekPlanRepository plans,
        IShoppingListRepository lists,
        IPantryRepository pantry,
        ILiveNotices notices,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IFoodCatalogue foods,
        IHouseholdRepository households,
        IEaterRepository eaters,
        ICookLogRepository cookLog,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekAddedToShoppingList>(new WeekInvalid(problem));

        var plan = await plans.GetAsync(householdId, command.Monday, cancellationToken);
        if (command.MealIds?.Any(id => WeekPlanRules.Find(plan, id) is null) == true)
            return Result.Fail<WeekAddedToShoppingList>(new NoSuchPlannedMeal());

        var mealIds = await DecideMealIdsAsync(
            plan,
            command.MealIds,
            command.From,
            householdId,
            cookLog,
            cancellationToken
        );
        var catalogue = await foods.GetAsync(cancellationToken);
        var found = await FindMealRecipesAsync(
            plan,
            mealIds,
            householdId,
            recipes,
            cancellationToken
        );
        if (found.Count == 0)
            return Result.Fail<WeekAddedToShoppingList>(new NoRecipeMealsToShop());

        var (shares, leftOut) = await BuildRecipeSharesAsync(
            found,
            command.LeaveOutPantry ? await pantry.GetAsync(householdId, cancellationToken) : null,
            command.LeftOut ?? [],
            householdId,
            recipes,
            catalogue,
            cancellationToken
        );
        var shopped = WeekShopping.FindMealScales(
            plan,
            mealIds,
            [.. found.Select(f => f.Recipe.Id)]
        );

        var now = clock.GetUtcNow();
        IReadOnlyList<Guid> replaced = [];
        var kept = await lists.UpdateAsync(
            householdId,
            list =>
            {
                replaced =
                [
                    .. shares
                        .Select(s => s.RecipeId)
                        .Where(id => ShoppingListRules.HasRecipe(list, id)),
                ];
                return ShoppingListRules.ReplaceRecipes(list, shares, now);
            },
            cancellationToken
        );
        await notices.NotifyChangedAsync(
            householdId,
            LiveEntity.ShoppingList,
            kept!.Version,
            cancellationToken
        );

        var marked = await plans.UpdateAsync(
            householdId,
            command.Monday,
            week => WeekPlanRules.MarkAddedToShopping(week, now, shopped),
            cancellationToken
        );
        return Result.Ok(
            new WeekAddedToShoppingList(
                DescribeRecipesToShop(plan, mealIds, found),
                replaced,
                ShoppingListRules.BuildView(kept, catalogue),
                await WeekPlanReading.BuildWeekPlanViewAsync(
                    marked!,
                    householdId,
                    households,
                    eaters,
                    recipes,
                    photos,
                    cookLog,
                    foods,
                    cancellationToken
                ),
                leftOut
            )
        );
    }

    public static async Task<Result<WeekShoppingPreview>> Handle(
        PreviewWeekOnShoppingList query,
        IWeekPlanRepository plans,
        IShoppingListRepository lists,
        IPantryRepository pantry,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        ICookLogRepository cookLog,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(query.Monday) is { } problem)
            return Result.Fail<WeekShoppingPreview>(new WeekInvalid(problem));

        var plan = await plans.GetAsync(householdId, query.Monday, cancellationToken);
        if (query.MealIds?.Any(id => WeekPlanRules.Find(plan, id) is null) == true)
            return Result.Fail<WeekShoppingPreview>(new NoSuchPlannedMeal());
        Recipe? held = null;
        if (query.RecipeId is { } heldId)
        {
            held = await recipes.FindAsync(householdId, heldId, cancellationToken);
            if (held is null)
                return Result.Fail<WeekShoppingPreview>(new NoSuchRecipe());
        }

        var catalogue = await foods.GetAsync(cancellationToken);
        var kept = await pantry.GetAsync(householdId, cancellationToken);
        var leaveOutFrom = query.LeaveOutPantry ? kept : null;
        var mealIds = await DecideMealIdsAsync(
            plan,
            query.MealIds,
            query.From,
            householdId,
            cookLog,
            cancellationToken
        );
        var found = await FindMealRecipesAsync(
            plan,
            mealIds,
            householdId,
            recipes,
            cancellationToken
        );
        var (shares, leftOut) = await BuildRecipeSharesAsync(
            found,
            leaveOutFrom,
            [],
            householdId,
            recipes,
            catalogue,
            cancellationToken
        );

        var now = clock.GetUtcNow();
        var before = await lists.GetAsync(householdId, cancellationToken);
        var withWeek = ShoppingListRules.ReplaceRecipes(before, shares, now);
        var withRecipe = withWeek;
        if (held is not null)
        {
            var (heldShares, _) = await BuildRecipeSharesAsync(
                [(held, Rational.One)],
                leaveOutFrom,
                [],
                householdId,
                recipes,
                catalogue,
                cancellationToken
            );
            withRecipe = ShoppingListRules.ReplaceRecipes(withWeek, heldShares, now);
        }

        return Result.Ok(
            new WeekShoppingPreview(
                ShoppingListRules.BuildView(withRecipe, catalogue),
                ShoppingListRules.FindSameItems(
                    withWeek,
                    ShoppingListRules.FindChangedItems(before, withWeek, catalogue),
                    withRecipe
                ),
                ShoppingListRules.FindChangedItems(withWeek, withRecipe, catalogue),
                ShoppingListRules.GroupThingsToBuy(
                    [.. shares.SelectMany(s => s.Entries)],
                    catalogue
                ),
                PantryRules.FindOnHandFoods(kept).Count > 0
                    || PantryRules.FindOnHandOwnKeys(kept).Count > 0,
                leftOut,
                DescribeRecipesToShop(plan, mealIds, found),
                [
                    .. shares
                        .Select(s => s.RecipeId)
                        .Where(id => ShoppingListRules.HasRecipe(before, id)),
                ]
            )
        );
    }

    /// <summary>The named meals as they are; with none named, the meals still to put on the list.</summary>
    private static async Task<IReadOnlyList<Guid>> DecideMealIdsAsync(
        WeekPlan plan,
        IReadOnlyList<Guid>? named,
        DateOnly? from,
        Guid householdId,
        ICookLogRepository cookLog,
        CancellationToken cancellationToken
    )
    {
        if (named is not null)
            return named;
        var recipeMeals = plan
            .Meals.Where(m => m.Kind == PlannedMealKind.Recipe)
            .Select(m => m.Id)
            .ToList();
        var cooked =
            recipeMeals.Count > 0
                ? (
                    await cookLog.ListForPlannedMealsAsync(
                        householdId,
                        recipeMeals,
                        cancellationToken
                    )
                )
                    .Select(e => e.PlannedMealId)
                    .OfType<Guid>()
                    .ToHashSet()
                : [];
        return WeekShopping.FindMealsToPutOn(plan, from, cooked);
    }

    /// <summary>Each found recipe with its title, its scale and its meals among <paramref name="mealIds"/>.</summary>
    private static IReadOnlyList<WeekRecipeToShop> DescribeRecipesToShop(
        WeekPlan plan,
        IReadOnlyList<Guid> mealIds,
        IReadOnlyList<(Recipe Recipe, Rational Scale)> found
    )
    {
        var meals = plan
            .Meals.Where(m => m.Kind == PlannedMealKind.Recipe && mealIds.Contains(m.Id))
            .ToLookup(m => m.RecipeId);
        return
        [
            .. found.Select(f => new WeekRecipeToShop(
                f.Recipe.Id,
                f.Recipe.Title,
                f.Scale,
                [.. meals[f.Recipe.Id].Select(m => m.Day).Distinct().Order()],
                [.. meals[f.Recipe.Id].Select(m => m.Id)]
            )),
        ];
    }

    /// <summary>The recipes of the named meals that the household still has, each at the sum of its meals' scales.</summary>
    private static async Task<IReadOnlyList<(Recipe Recipe, Rational Scale)>> FindMealRecipesAsync(
        WeekPlan plan,
        IReadOnlyList<Guid> mealIds,
        Guid householdId,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var found = new List<(Recipe Recipe, Rational Scale)>();
        foreach (var share in WeekShopping.SumRecipeScales(plan, mealIds))
            if (
                await recipes.FindAsync(householdId, share.RecipeId, cancellationToken) is
                { } recipe
            )
                found.Add((recipe, share.Scale));
        return found;
    }

    /// <summary>
    /// Each recipe's entries for the list, less the lines named and those <paramref name="leaveOutFrom"/> covers, with the foods on hand
    /// that were left out. A null pantry covers nothing.
    /// </summary>
    private static async Task<(
        IReadOnlyList<(Guid RecipeId, IReadOnlyList<ShoppingEntry> Entries)> Shares,
        IReadOnlyList<LeftOutFood> LeftOut
    )> BuildRecipeSharesAsync(
        IReadOnlyList<(Recipe Recipe, Rational Scale)> found,
        HouseholdPantry? leaveOutFrom,
        IReadOnlyList<Guid> leftOutLineIds,
        Guid householdId,
        IRecipeRepository recipes,
        FoodCatalogue catalogue,
        CancellationToken cancellationToken
    )
    {
        var linked = await LinkedRecipesToShop.ReadAsync(
            recipes,
            householdId,
            found.Select(f => f.Recipe),
            cancellationToken
        );
        var covered = leaveOutFrom is null
            ? WeekLeftOut.Nothing
            : WeekPantry.FindLeftOutLines(
                found.Select(f => f.Recipe),
                linked,
                catalogue,
                leaveOutFrom
            );
        return (
            [
                .. found.Select(f =>
                    (
                        f.Recipe.Id,
                        ShoppingEntries.FromRecipe(
                            f.Recipe,
                            f.Scale,
                            (covered.LineIds.GetValueOrDefault(f.Recipe.Id) ?? new HashSet<Guid>())
                                .Union(leftOutLineIds)
                                .ToHashSet(),
                            linked,
                            catalogue
                        )
                    )
                ),
            ],
            covered.Foods
        );
    }
}
