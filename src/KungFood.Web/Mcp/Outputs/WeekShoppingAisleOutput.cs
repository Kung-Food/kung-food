namespace KungFood.Web.Mcp.Outputs;

internal sealed record WeekShoppingAisleOutput(
    string? Aisle,
    IReadOnlyList<WeekShoppingThingOutput> Things
);
