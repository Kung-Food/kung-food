namespace KungFood.Domain.Pantry;

/// <summary>
/// One entry of a batch, as it was written. A null field was left out. <paramref name="Action"/> is null when the entry names none we
/// know.
/// </summary>
/// <param name="OtherFields">What the entry states under names no action has, each with its value as written.</param>
public sealed record PantryBatchEntry(
    PantryBatchAction? Action,
    string? Name = null,
    string? FoodId = null,
    string? Id = null,
    string? Location = null,
    string? State = null,
    string? Amount = null,
    string? UseBy = null,
    IReadOnlyDictionary<string, string?>? OtherFields = null
);
