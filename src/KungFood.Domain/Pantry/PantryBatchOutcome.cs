using KungFood.Domain.Foods;

namespace KungFood.Domain.Pantry;

/// <summary>What became of one entry.</summary>
/// <param name="Item">
/// The item as it stands after the whole batch, or as it was when it was removed; for <see cref="PantryBatchRefusal.AmountThere"/>, the
/// item that has the amount.
/// </param>
/// <param name="Field">The field of a <see cref="PantryBatchRefusal.FieldNotTaken"/>.</param>
/// <param name="Locations">The locations there were when a location was needed or not found.</param>
/// <param name="LooksLike">The food the catalogue reads in the words of an added own item.</param>
/// <param name="LooksLikeThere">The stock of <paramref name="LooksLike"/> that the item's location already lists.</param>
public sealed record PantryBatchOutcome(
    PantryBatchEntry? Entry,
    PantryBatchStatus Status,
    PantryBatchItem? Item = null,
    PantryBatchRefusal? Refusal = null,
    string? Field = null,
    IReadOnlyList<string>? Locations = null,
    Food? LooksLike = null,
    PantryStock? LooksLikeThere = null
);
