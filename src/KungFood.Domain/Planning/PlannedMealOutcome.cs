namespace KungFood.Domain.Planning;

/// <summary>A meal a batch edited or removed, as it was and as it is; <paramref name="After"/> is null when it was removed.</summary>
public sealed record PlannedMealOutcome(PlannedMeal Before, PlannedMeal? After)
{
    public bool IsUnchanged =>
        After is not null
        && After.Day == Before.Day
        && After.Scale == Before.Scale
        && After.Note == Before.Note
        && After.EaterIds.SequenceEqual(Before.EaterIds);

    /// <summary>Whether the meal was put on the shopping list and the list no longer matches what this batch made of it.</summary>
    public bool IsShoppingListOutOfStep =>
        Before.ShoppedScale is { } shopped
        && (After is null || (After.Scale != Before.Scale && After.Scale != shopped));
}
