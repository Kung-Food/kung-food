using FluentResults;
using KungFood.Application.Planning;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Recipes;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Planning;

/// <summary>Changes several planned meals of a week together, all or none.</summary>
[WolverineHandler]
public static class WeekPlanUpdateHandlers
{
    public static async Task<Result<WeekPlanUpdate>> Handle(
        UpdateWeekPlan command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekPlanUpdate>(new WeekInvalid(problem));
        var named = command
            .Changes.Select(c => c.MealId)
            .Concat(command.RemoveMealIds)
            .Distinct()
            .ToList();
        if (named.Count is 0 or > WeekPlanBatch.MaxMeals)
            return Result.Fail<WeekPlanUpdate>(new PlannedMealCountInvalid(WeekPlanBatch.MaxMeals));

        var householdId = command.Caller.HouseholdId;
        var roster = await WeekPlanReading.ReadRosterAsync(
            householdId,
            households,
            eaters,
            cancellationToken
        );
        var (edits, unreadable) = ReadPlannedMealEdits(command.Changes, roster);
        if (unreadable.Count > 0)
            return Result.Fail<WeekPlanUpdate>(new PlannedMealChangesRefused(unreadable));

        var seen = await plans.GetAsync(householdId, command.Monday, cancellationToken);
        var facts = await ReadAllergyFactsAsync(
            householdId,
            seen,
            edits,
            roster,
            recipes,
            foods,
            cancellationToken
        );
        WeekPlan stored = seen;
        WeekPlanBatchResult batch = new(seen, [], []);
        IReadOnlyList<PlannedMealChangeRefusal> refusals = [];
        var needsConfirmation = !command.Confirm && command.RemoveMealIds.Count > 0;
        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan =>
            {
                stored = plan;
                batch = WeekPlanBatch.Apply(
                    plan,
                    edits,
                    command.RemoveMealIds,
                    [.. roster.Select(e => e.Id)]
                );
                refusals = ListChangeRefusals(batch, seen, plan, named, roster, facts);
                return
                    refusals.Count > 0
                    || needsConfirmation
                    || batch.Outcomes.All(o => o.IsUnchanged)
                    ? null
                    : batch.Plan;
            },
            cancellationToken
        );
        if (refusals.Count > 0)
            return Result.Fail<WeekPlanUpdate>(new PlannedMealChangesRefused(refusals));

        Task<WeekPlanView> ViewAsync(WeekPlan plan) =>
            WeekPlanReading.BuildWeekPlanViewAsync(
                plan,
                householdId,
                households,
                eaters,
                recipes,
                photos,
                cookLog,
                foods,
                cancellationToken
            );
        var before = await ViewAsync(stored);
        var after = kept is null ? before : await ViewAsync(kept);
        return Result.Ok(
            new WeekPlanUpdate(
                !needsConfirmation,
                needsConfirmation ? [] : batch.Outcomes,
                needsConfirmation
                    ? [.. batch.Outcomes.Where(o => o.After is null).Select(o => o.Before)]
                    : [],
                before,
                after,
                needsConfirmation
                    ? new Dictionary<Guid, IReadOnlyList<Guid>>()
                    : FindMealsStillToCook(batch.Outcomes, after, command.Today)
            )
        );
    }

    /// <summary>Reads each change's typed values, gathering a refusal for every one that cannot be read.</summary>
    private static (
        IReadOnlyList<PlannedMealEdit> Edits,
        IReadOnlyList<PlannedMealChangeRefusal> Refusals
    ) ReadPlannedMealEdits(IReadOnlyList<PlannedMealChange> changes, IReadOnlyList<Eater> roster)
    {
        List<PlannedMealEdit> edits = [];
        List<PlannedMealChangeRefusal> refusals = [];
        foreach (var change in changes)
        {
            var read = ReadPlannedMealEdit(change, roster);
            if (read.IsFailed)
                refusals.Add(new PlannedMealChangeRefusal(change.MealId, read.Errors[0]));
            else
                edits.Add(read.Value);
        }
        return (edits, refusals);
    }

    private static Result<PlannedMealEdit> ReadPlannedMealEdit(
        PlannedMealChange change,
        IReadOnlyList<Eater> roster
    )
    {
        var scale = change.Scale is null ? null : CookLogRules.ParseScale(change.Scale);
        if (change.Scale is not null && scale is null)
            return Result.Fail<PlannedMealEdit>(
                new PlannedMealScaleInvalid(CookLogRules.ScalePartMax)
            );
        var note = WeekPlanRules.CleanNote(change.Note);
        if (note is { Length: > WeekPlanRules.NoteMaxLength })
            return Result.Fail<PlannedMealEdit>(
                new PlannedMealNoteTooLong(WeekPlanRules.NoteMaxLength)
            );
        IReadOnlyList<Guid>? eating = null;
        if (change.EaterIds is not null)
        {
            var resolved = WeekPlanReading.ResolveEaters(change.EaterIds, roster);
            if (resolved.IsFailed)
                return resolved.ToResult<PlannedMealEdit>();
            eating = resolved.Value;
        }
        return Result.Ok(
            new PlannedMealEdit(
                change.MealId,
                change.Day,
                scale,
                eating,
                change.Note is not null,
                note
            )
        );
    }

    /// <summary>
    /// Reads what an allergy check needs of the recipes of the meals whose eaters an edit gives; no verdicts, which only warn.
    /// </summary>
    private static async Task<PlanCheckFacts> ReadAllergyFactsAsync(
        Guid householdId,
        WeekPlan plan,
        IReadOnlyList<PlannedMealEdit> edits,
        IReadOnlyList<Eater> roster,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var recipeIds = edits
            .Where(e => e.EaterIds is not null)
            .Select(e => WeekPlanRules.Find(plan, e.MealId))
            .Select(m => m?.LeftoversOf is { } of ? WeekPlanRules.Find(plan, of) : m)
            .Select(m => m?.RecipeId)
            .OfType<Guid>()
            .Distinct()
            .ToList();
        if (recipeIds.Count == 0 || roster.All(e => e.FoodExclusions.Count == 0))
            return new PlanCheckFacts([], [], new Dictionary<Guid, IReadOnlyList<LineFood>>());
        return new PlanCheckFacts(
            [
                .. (
                    await recipes.ListAsync(householdId, cancellationToken: cancellationToken)
                ).Select(CandidateRecipe.CreateFromListing),
            ],
            [],
            await RecipeFoodsToCheck.ReadAsync(
                householdId,
                roster,
                recipeIds,
                recipes,
                foods,
                cancellationToken
            )
        );
    }

    /// <summary>
    /// Every refusal of a batch over the stored plan: the batch's own, the meals that were not in the plan the food facts were read
    /// for, and the added eaters with an allergy.
    /// </summary>
    private static IReadOnlyList<PlannedMealChangeRefusal> ListChangeRefusals(
        WeekPlanBatchResult batch,
        WeekPlan seen,
        WeekPlan stored,
        IReadOnlyList<Guid> named,
        IReadOnlyList<Eater> roster,
        PlanCheckFacts facts
    )
    {
        var added = WeekPlanBatch.ListAddedEaters(stored, batch.Outcomes, roster);
        return
        [
            .. batch.Refusals.Select(r => new PlannedMealChangeRefusal(
                r.MealId,
                ToPlannedMealError(r.Problem)
            )),
            .. named
                .Where(id =>
                    WeekPlanRules.Find(seen, id) is null
                    && WeekPlanRules.Find(stored, id) is not null
                )
                .Select(id => new PlannedMealChangeRefusal(id, new NoSuchPlannedMeal())),
            .. PlanCheck
                .Check([.. added.Select(a => a.Meal)], new Dictionary<DateOnly, int>(), facts)
                .Where(m => m.Blocked)
                .Select(m => new PlannedMealChangeRefusal(
                    added[m.Index].MealId,
                    new PickHasAllergyConflict(m)
                )),
        ];
    }

    private static IError ToPlannedMealError(PlannedMealProblem problem) =>
        problem switch
        {
            PlannedMealProblem.NoSuchMeal => new NoSuchPlannedMeal(),
            PlannedMealProblem.NamedTwice => new PlannedMealNamedTwice(),
            PlannedMealProblem.AlsoRemoved => new PlannedMealAlsoRemoved(),
            PlannedMealProblem.NothingToChange => new PlannedMealChangeEmpty(),
            PlannedMealProblem.NotRecipeMeal => new PlannedMealNotRecipeMeal(),
            PlannedMealProblem.DayOutsideWeek => new PlannedPlaceInvalid(true),
            PlannedMealProblem.DayFull => new PlanDayFull(WeekPlanRules.MaxMealsPerDay),
            PlannedMealProblem.LeftoversBeforeSource => new LeftoversBeforeSource(false),
            _ => new LeftoversBeforeSource(true),
        };

    /// <summary>
    /// For each recipe the shopping list is out of step with, its meals of the week still to cook from today on; none for a gone recipe.
    /// </summary>
    private static Dictionary<Guid, IReadOnlyList<Guid>> FindMealsStillToCook(
        IReadOnlyList<PlannedMealOutcome> outcomes,
        WeekPlanView week,
        DateOnly today
    )
    {
        var plan = new WeekPlan(
            week.Monday,
            [.. week.Meals.Where(m => !m.RecipeGone).Select(m => m.Meal)]
        );
        var cooked = week
            .Meals.Where(m => m.Outcome == PlannedOutcome.Cooked)
            .Select(m => m.Meal.Id)
            .ToHashSet();
        var open = WeekShopping.FindOpenMeals(plan, today, cooked);
        return outcomes
            .Where(o => o.IsShoppingListOutOfStep)
            .Select(o => o.Before.RecipeId!.Value)
            .Distinct()
            .ToDictionary(
                recipeId => recipeId,
                recipeId =>
                    (IReadOnlyList<Guid>)
                        [.. open.Where(m => m.RecipeId == recipeId).Select(m => m.Id)]
            );
    }
}
