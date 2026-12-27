namespace KungFood.Domain.Planning;

/// <summary>What <see cref="WeekPlanBatch"/> made of a week. The plan is only to be kept when there are no refusals.</summary>
public sealed record WeekPlanBatchResult(
    WeekPlan Plan,
    IReadOnlyList<PlannedMealOutcome> Outcomes,
    IReadOnlyList<PlannedMealRefusal> Refusals
);
