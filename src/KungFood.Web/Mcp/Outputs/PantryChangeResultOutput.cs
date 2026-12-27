namespace KungFood.Web.Mcp.Outputs;

/// <param name="Position">The entry's place in the call, from 1.</param>
/// <param name="Action">The entry's action: add, set, remove or add_location; absent when it named none of them.</param>
/// <param name="Result">added, changed, unchanged, removed or refused.</param>
/// <param name="Item">The item as it now stands, or as it was when removed.</param>
/// <param name="Location">The location the item is in.</param>
/// <param name="LooksLike">The catalogue food an added own item looks like; set the item with its foodId to link it.</param>
internal sealed record PantryChangeResultOutput(
    int Position,
    string? Action,
    string Result,
    string Message,
    PantryItemOutput? Item,
    string? Location,
    PantryFoodRefOutput? LooksLike
);
