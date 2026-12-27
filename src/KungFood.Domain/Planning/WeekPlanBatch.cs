using KungFood.Domain.Eaters;

namespace KungFood.Domain.Planning;

/// <summary>Edits and removals of several planned meals of one week, made together by the rules of <see cref="WeekPlanRules"/>.</summary>
public static class WeekPlanBatch
{
    public const int MaxMeals = 21;

    /// <summary>
    /// The week after every removal and edit, what became of each meal named, and what cannot be done. Leftovers and room on a day are
    /// judged on the week the whole batch leaves, once every entry by itself can be made.
    /// </summary>
    public static WeekPlanBatchResult Apply(
        WeekPlan plan,
        IReadOnlyList<PlannedMealEdit> edits,
        IReadOnlyList<Guid> removeIds,
        IReadOnlyCollection<Guid> rosterIds
    )
    {
        List<PlannedMealRefusal> refusals = [];
        var (changed, removed) = RemoveMeals(plan, removeIds, refusals);
        var accepted = SelectEdits(plan, edits, removed, refusals);
        changed = accepted.Aggregate(changed, (week, e) => ChangeValues(week, e, rosterIds));
        var moved = accepted
            .Where(e => e.Day is { } day && day != WeekPlanRules.Find(plan, e.MealId)!.Day)
            .OrderBy(e => WeekPlanRules.Find(plan, e.MealId)!.Kind == PlannedMealKind.Leftovers)
            .ToList();
        var movedIds = moved.Select(e => e.MealId).ToHashSet();
        changed = moved.Aggregate(changed, (week, e) =>
            WeekPlanRules.Place(
                week,
                e.MealId,
                e.Day!.Value,
                FindPlaceOnDay(week, e.MealId, e.Day.Value, movedIds)
            )!
        );
        if (refusals.Count == 0)
        {
            refusals.AddRange(FindFullDays(changed, moved));
            refusals.AddRange(FindMisplacedLeftovers(changed, moved));
        }

        return new WeekPlanBatchResult(
            changed,
            [
                .. accepted
                    .Select(e => e.MealId)
                    .Concat(removed)
                    .Select(id => new PlannedMealOutcome(
                        WeekPlanRules.Find(plan, id)!,
                        WeekPlanRules.Find(changed, id)
                    )),
            ],
            refusals
        );
    }

    /// <summary>For each meal that gained eaters, those gained and the recipe they are to eat.</summary>
    public static IReadOnlyList<AddedMealEaters> ListAddedEaters(
        WeekPlan plan,
        IReadOnlyList<PlannedMealOutcome> outcomes,
        IReadOnlyList<Eater> roster
    )
    {
        List<AddedMealEaters> added = [];
        foreach (var (before, after) in outcomes)
        {
            if (after is null)
                continue;
            var gained = roster
                .Where(e => after.EaterIds.Contains(e.Id) && !before.EaterIds.Contains(e.Id))
                .ToList();
            var source = after.LeftoversOf is { } of ? WeekPlanRules.Find(plan, of) : after;
            if (gained.Count > 0 && source?.RecipeId is { } recipeId)
                added.Add(
                    new AddedMealEaters(after.Id, new PlanCheckMeal(after.Day, recipeId, gained))
                );
        }
        return added;
    }

    /// <summary>The week without the meals named and their leftovers, and the ids of all that went.</summary>
    private static (WeekPlan Plan, IReadOnlyList<Guid> Removed) RemoveMeals(
        WeekPlan plan,
        IReadOnlyList<Guid> removeIds,
        List<PlannedMealRefusal> refusals
    )
    {
        var changed = plan;
        List<Guid> removed = [];
        foreach (var id in removeIds.Distinct())
        {
            if (WeekPlanRules.Find(plan, id) is null)
            {
                refusals.Add(new PlannedMealRefusal(id, PlannedMealProblem.NoSuchMeal));
                continue;
            }
            removed.Add(id);
            removed.AddRange(plan.Meals.Where(m => m.LeftoversOf == id).Select(m => m.Id));
            changed = WeekPlanRules.Remove(changed, id) ?? changed;
        }
        return (changed, [.. removed.Distinct()]);
    }

    /// <summary>The edits that can be made by themselves; every other adds its refusal.</summary>
    private static IReadOnlyList<PlannedMealEdit> SelectEdits(
        WeekPlan plan,
        IReadOnlyList<PlannedMealEdit> edits,
        IReadOnlyList<Guid> removed,
        List<PlannedMealRefusal> refusals
    )
    {
        List<PlannedMealEdit> accepted = [];
        foreach (var named in edits.GroupBy(e => e.MealId))
        {
            var edit = named.First();
            if (FindEditProblem(plan, edit, named.Count(), removed) is { } problem)
                refusals.Add(new PlannedMealRefusal(edit.MealId, problem));
            else
                accepted.Add(edit);
        }
        return accepted;
    }

    private static PlannedMealProblem? FindEditProblem(
        WeekPlan plan,
        PlannedMealEdit edit,
        int timesNamed,
        IReadOnlyList<Guid> removed
    )
    {
        if (WeekPlanRules.Find(plan, edit.MealId) is not { } meal)
            return PlannedMealProblem.NoSuchMeal;
        if (timesNamed > 1)
            return PlannedMealProblem.NamedTwice;
        if (removed.Contains(meal.Id))
            return PlannedMealProblem.AlsoRemoved;
        if (edit is { Day: null, Scale: null, EaterIds: null, ChangesNote: false })
            return PlannedMealProblem.NothingToChange;
        if (edit.Scale is not null && meal.Kind != PlannedMealKind.Recipe)
            return PlannedMealProblem.NotRecipeMeal;
        if (edit.Day is { } day && !WeekPlanRules.IsInWeek(plan.Monday, day))
            return PlannedMealProblem.DayOutsideWeek;
        return null;
    }

    /// <summary>The week with the edit's scale, eaters and note; its day is left for the moves.</summary>
    private static WeekPlan ChangeValues(
        WeekPlan plan,
        PlannedMealEdit edit,
        IReadOnlyCollection<Guid> rosterIds
    )
    {
        var meal = WeekPlanRules.Find(plan, edit.MealId)!;
        var sameEaters =
            edit.EaterIds is null
            || edit.EaterIds.ToHashSet().SetEquals(meal.EaterIds.Intersect(rosterIds));
        return WeekPlanRules.Change(
            plan,
            meal.Id,
            edit.Scale ?? meal.Scale,
            sameEaters ? meal.EaterIds : edit.EaterIds!,
            edit.ChangesNote ? edit.Note : meal.Note
        )!;
    }

    /// <summary>
    /// Where a moved meal goes on its day: directly before the first of its leftovers that stay there, else last.
    /// </summary>
    private static int FindPlaceOnDay(
        WeekPlan plan,
        Guid mealId,
        DateOnly day,
        IReadOnlySet<Guid> movedIds
    )
    {
        var others = plan
            .Meals.Where(m => m.Day == day && m.Id != mealId)
            .OrderBy(m => m.Position)
            .ToList();
        var leftovers = others.FindIndex(m => m.LeftoversOf == mealId && !movedIds.Contains(m.Id));
        return leftovers < 0 ? int.MaxValue : leftovers;
    }

    private static IEnumerable<PlannedMealRefusal> FindFullDays(
        WeekPlan changed,
        IReadOnlyList<PlannedMealEdit> moved
    ) =>
        moved
            .Where(e =>
                WeekPlanRules.CountMealsOn(changed, e.Day!.Value) > WeekPlanRules.MaxMealsPerDay
            )
            .Select(e => new PlannedMealRefusal(e.MealId, PlannedMealProblem.DayFull));

    /// <summary>Refuses the moves that put leftovers before the meal they are of.</summary>
    private static IEnumerable<PlannedMealRefusal> FindMisplacedLeftovers(
        WeekPlan changed,
        IReadOnlyList<PlannedMealEdit> moved
    )
    {
        var misplaced = changed
            .Meals.Where(m =>
                m.Kind == PlannedMealKind.Leftovers
                && WeekPlanRules.FindLeftoversProblem(changed, m) is not null
            )
            .ToList();
        foreach (var edit in moved)
        {
            if (misplaced.Any(m => m.Id == edit.MealId))
                yield return new PlannedMealRefusal(
                    edit.MealId,
                    PlannedMealProblem.LeftoversBeforeSource
                );
            else if (misplaced.Any(m => m.LeftoversOf == edit.MealId))
                yield return new PlannedMealRefusal(
                    edit.MealId,
                    PlannedMealProblem.SourceAfterLeftovers
                );
        }
    }
}
