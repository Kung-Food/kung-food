namespace KungFood.Domain.Pantry;

/// <summary>Why an entry of a batch is refused.</summary>
public enum PantryBatchRefusal
{
    EntryMissing,
    ActionUnknown,
    FieldNotTaken,
    NameOrFoodNeeded,
    NameInvalid,
    FoodUnknown,
    IdInvalid,
    NoSuchItem,
    NothingToSet,
    StateUnknown,
    AmountInvalid,
    UseByInvalid,
    LocationNeeded,
    NoSuchLocation,
    LocationNameMissing,
    LocationNameTooLong,
    LocationNameTaken,
    AlreadyThere,
    AmountThere,
    NotAnOwnItem,
}
