using KungFood.Domain.Households;
using KungFood.Domain.Pantry;

namespace KungFood.Application.Pantry;

/// <summary>
/// Applies up to <see cref="PantryBatch.MaxEntries"/> entries in order as one change to the pantry, with one notice. A batch that would
/// take an item off changes nothing unless <paramref name="Confirm"/> is true; the answer then names what it would remove.
/// </summary>
public sealed record UpdatePantry(
    Caller Caller,
    IReadOnlyList<PantryBatchEntry?> Entries,
    bool Confirm = false
) : IHouseholdScoped;
