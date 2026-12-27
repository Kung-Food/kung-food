using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>What <see cref="UpdateWeekPlan"/> did.</summary>
/// <param name="Applied">False when the removals still need confirmation, and so nothing was kept.</param>
/// <param name="Meals">What became of each meal named or removed; none when not applied.</param>
/// <param name="WouldRemove">What a call that needs confirmation would remove, leftovers included.</param>
/// <param name="Before">The week as it was.</param>
/// <param name="Week">The week as it now stands.</param>
/// <param name="StillToCook">For each recipe the shopping list is out of step with, its meals of the week still to cook.</param>
public sealed record WeekPlanUpdate(
    bool Applied,
    IReadOnlyList<PlannedMealOutcome> Meals,
    IReadOnlyList<PlannedMeal> WouldRemove,
    WeekPlanView Before,
    WeekPlanView Week,
    IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> StillToCook
);
