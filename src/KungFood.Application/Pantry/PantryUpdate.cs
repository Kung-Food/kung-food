using KungFood.Domain.Pantry;

namespace KungFood.Application.Pantry;

/// <summary>
/// The answer to a batch. When <paramref name="Applied"/> is false the batch had a removal nobody confirmed and changed nothing:
/// <paramref name="WouldRemove"/> names what it would take off, and only the outcomes that refuse an entry mean anything.
/// </summary>
/// <param name="Outcomes">What became of each entry, in order.</param>
/// <param name="Locations">The names of the locations as the pantry now stands.</param>
public sealed record PantryUpdate(
    bool Applied,
    IReadOnlyList<PantryBatchOutcome> Outcomes,
    IReadOnlyList<PantryBatchItem> WouldRemove,
    IReadOnlyList<string> Locations
);
