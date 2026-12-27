namespace KungFood.Domain.Pantry;

/// <summary>What became of one entry of a batch.</summary>
public enum PantryBatchStatus
{
    Added,
    Changed,
    Unchanged,
    Removed,
    LocationAdded,
    Refused,
}
