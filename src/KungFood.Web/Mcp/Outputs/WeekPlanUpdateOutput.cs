namespace KungFood.Web.Mcp.Outputs;

/// <param name="Changed">True when the week was written.</param>
/// <param name="NeedsConfirmation">True when nothing was changed because the removals were not confirmed.</param>
/// <param name="Meals">What became of each meal named or removed; empty when nothing was done.</param>
/// <param name="WouldRemove">What a call that needs confirmation would remove, leftovers included.</param>
/// <param name="Refused">Each meal that could not be changed or removed, with why.</param>
/// <param name="Week">The week as it now stands; absent when the call was refused.</param>
internal sealed record WeekPlanUpdateOutput(
    bool Changed,
    bool NeedsConfirmation,
    IReadOnlyList<UpdatedMealOutput> Meals,
    IReadOnlyList<MealToRemoveOutput> WouldRemove,
    IReadOnlyList<RefusedMealChangeOutput> Refused,
    WeekPlanOutput? Week
);
