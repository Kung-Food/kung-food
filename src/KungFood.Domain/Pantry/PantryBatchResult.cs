namespace KungFood.Domain.Pantry;

/// <summary>The pantry after a batch, and what became of each entry in order.</summary>
public sealed record PantryBatchResult(
    HouseholdPantry Pantry,
    IReadOnlyList<PantryBatchOutcome> Outcomes
)
{
    public bool HasChange =>
        Outcomes.Any(o =>
            o.Status is not (PantryBatchStatus.Unchanged or PantryBatchStatus.Refused)
        );

    public bool HasRemoval => Outcomes.Any(o => o.Status == PantryBatchStatus.Removed);
}
