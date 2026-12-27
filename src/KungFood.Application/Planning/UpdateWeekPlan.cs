using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>
/// Changes and removes meals of one week, all or nothing. Without <paramref name="Confirm"/> a call that removes keeps nothing and
/// answers what would go.
/// </summary>
public sealed record UpdateWeekPlan(
    Caller Caller,
    DateOnly Monday,
    IReadOnlyList<PlannedMealChange> Changes,
    IReadOnlyList<Guid> RemoveMealIds,
    DateOnly Today,
    bool Confirm = false
) : IHouseholdScoped;
