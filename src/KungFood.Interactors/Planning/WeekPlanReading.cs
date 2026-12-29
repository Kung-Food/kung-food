using FluentResults;
using KungFood.Application.Planning;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Recipes;
using KungFood.Repositories;

namespace KungFood.Interactors.Planning;

/// <summary>Reads a week plan as it is shown, and the eaters its meals are for.</summary>
internal static class WeekPlanReading
{
    internal static async Task<IReadOnlyList<Eater>> ReadRosterAsync(
        Guid householdId,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    ) =>
        await households.FindAsync(householdId, cancellationToken) is { } household
            ? EaterRules.BuildRoster(
                household,
                await eaters.ListAsync(householdId, cancellationToken)
            )
            : [];

    /// <summary>The ids of those eating; none given means the whole household.</summary>
    internal static Result<IReadOnlyList<Guid>> ResolveEaters(
        IReadOnlyList<Guid>? given,
        IReadOnlyList<Eater> roster
    )
    {
        if (given is null)
            return Result.Ok<IReadOnlyList<Guid>>([.. roster.Select(e => e.Id)]);
        if (given.Count == 0)
            return Result.Fail<IReadOnlyList<Guid>>(
                new PlannedMealEatersInvalid(PlannedMealEatersProblem.Empty)
            );
        if (given.Distinct().Count() != given.Count)
            return Result.Fail<IReadOnlyList<Guid>>(
                new PlannedMealEatersInvalid(PlannedMealEatersProblem.Repeated)
            );
        if (given.Any(id => roster.All(e => e.Id != id)))
            return Result.Fail<IReadOnlyList<Guid>>(
                new PlannedMealEatersInvalid(PlannedMealEatersProblem.Unknown)
            );
        return Result.Ok<IReadOnlyList<Guid>>([
            .. roster.Where(e => given.Contains(e.Id)).Select(e => e.Id),
        ]);
    }

    internal static async Task<WeekPlanView> BuildWeekPlanViewAsync(
        WeekPlan plan,
        Guid householdId,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var recipeMeals = plan
            .Meals.Where(m => m.Kind == PlannedMealKind.Recipe)
            .Select(m => m.Id)
            .ToList();
        var answers =
            recipeMeals.Count > 0
                ? (
                    await cookLog.ListForPlannedMealsAsync(
                        householdId,
                        recipeMeals,
                        cancellationToken
                    )
                )
                    .Where(e => e.PlannedMealId is not null)
                    .GroupBy(e => e.PlannedMealId!.Value)
                    .ToDictionary(g => g.Key, g => g.First())
                : [];
        var listings = new Dictionary<Guid, RecipeListing>();
        if (plan.Meals.Any(m => m.RecipeId is not null))
        {
            var photoOf = (await photos.ListAsync(householdId, cancellationToken)).ToDictionary(p =>
                p.RecipeId
            );
            foreach (
                var listing in await recipes.ListAsync(
                    householdId,
                    cancellationToken: cancellationToken
                )
            )
                listings[listing.Id] = listing with
                {
                    Photo = photoOf.GetValueOrDefault(listing.Id),
                };
        }
        var roster = await ReadRosterAsync(householdId, households, eaters, cancellationToken);
        var recipeIds = plan.Meals.Select(m => m.RecipeId).OfType<Guid>().Distinct().ToList();
        var foodsByRecipe = await RecipeFoodsToCheck.ReadAsync(
            householdId,
            roster,
            recipeIds,
            recipes,
            foods,
            cancellationToken
        );
        return WeekPlanRules.BuildView(plan, roster, listings, answers, foodsByRecipe);
    }
}
