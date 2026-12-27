using KungFood.Kitchen;

namespace KungFood.Domain.Planning;

/// <summary>How the meals of a week become recipes on the shopping list.</summary>
public static class WeekShopping
{
    /// <summary>
    /// The recipe meals from <paramref name="from"/> on (null: any day) that are neither cooked nor skipped, of each recipe that has such a
    /// meal not on the list at its present scale, in the order of the plan.
    /// </summary>
    public static IReadOnlyList<Guid> FindMealsToPutOn(
        WeekPlan plan,
        DateOnly? from,
        IReadOnlyCollection<Guid> cookedMealIds
    )
    {
        var open = FindOpenMeals(plan, from, cookedMealIds);
        var waiting = open.Where(m => !m.Shopped).Select(m => m.RecipeId).ToHashSet();
        return [.. open.Where(m => waiting.Contains(m.RecipeId)).Select(m => m.Id)];
    }

    /// <summary>
    /// The recipe meals from <paramref name="from"/> on (null: any day) that are neither cooked nor skipped, in the order of the plan.
    /// </summary>
    public static IReadOnlyList<PlannedMeal> FindOpenMeals(
        WeekPlan plan,
        DateOnly? from,
        IReadOnlyCollection<Guid> cookedMealIds
    ) =>
        [
            .. plan.Meals.Where(m =>
                m.Kind == PlannedMealKind.Recipe
                && m.RecipeId is not null
                && (from is null || m.Day >= from)
                && m.SkippedAt is null
                && !cookedMealIds.Contains(m.Id)
            ),
        ];

    /// <summary>
    /// The scale of each named recipe meal whose recipe is among <paramref name="recipeIds"/>: what goes on the list for it.
    /// </summary>
    public static IReadOnlyDictionary<Guid, Rational> FindMealScales(
        WeekPlan plan,
        IReadOnlyCollection<Guid> mealIds,
        IReadOnlyCollection<Guid> recipeIds
    ) =>
        plan
            .Meals.Where(m =>
                mealIds.Contains(m.Id)
                && m.Kind == PlannedMealKind.Recipe
                && m.RecipeId is { } recipeId
                && recipeIds.Contains(recipeId)
            )
            .ToDictionary(m => m.Id, m => m.Scale);

    /// <summary>
    /// The recipes of the named recipe meals, in the order the plan first has them, each at the exact sum of its meals' scales.
    /// Meals that are not recipe meals are left out; an id the plan does not have is ignored.
    /// </summary>
    public static IReadOnlyList<WeekRecipeScale> SumRecipeScales(
        WeekPlan plan,
        IReadOnlyCollection<Guid> mealIds
    ) =>
        [
            .. plan
                .Meals.Where(m =>
                    mealIds.Contains(m.Id)
                    && m.Kind == PlannedMealKind.Recipe
                    && m.RecipeId is not null
                )
                .GroupBy(m => m.RecipeId!.Value)
                .Select(g => new WeekRecipeScale(
                    g.Key,
                    g.Aggregate(Rational.Zero, (sum, meal) => sum + meal.Scale)
                )),
        ];
}
