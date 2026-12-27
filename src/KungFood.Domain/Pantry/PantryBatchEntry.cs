namespace KungFood.Domain.Pantry;

/// <summary>
/// One entry of a batch, as it was written. A null field was left out. <paramref name="Action"/> is null when the entry names none we
/// know.
/// </summary>
public sealed record PantryBatchEntry(
    PantryBatchAction? Action,
    string? Name = null,
    string? FoodId = null,
    string? Id = null,
    string? Location = null,
    string? State = null,
    string? Amount = null,
    string? UseBy = null
);
