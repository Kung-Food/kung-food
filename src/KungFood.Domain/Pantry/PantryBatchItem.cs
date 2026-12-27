namespace KungFood.Domain.Pantry;

/// <summary>An item as a batch answers it: the stock, the name it is read by and the location it is in.</summary>
public sealed record PantryBatchItem(PantryStock Stock, string Name, string Location);
