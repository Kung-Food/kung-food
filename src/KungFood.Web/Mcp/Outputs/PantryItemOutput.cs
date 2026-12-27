namespace KungFood.Web.Mcp.Outputs;

/// <param name="FoodId">The catalogue food it is; absent for an own item, kept in the member's words.</param>
/// <param name="State">have, low or out.</param>
/// <param name="Amount">The amount kept, in a form update_pantry reads back; absent when none is.</param>
/// <param name="UseBy">The day to use it by, as yyyy-MM-dd; absent when none is.</param>
internal sealed record PantryItemOutput(
    Guid Id,
    string Name,
    string? FoodId,
    string State,
    string? Amount,
    string? UseBy
);
