namespace KungFood.Web.Mcp.Outputs;

/// <param name="Locations">In the household's order, each with its items by name.</param>
internal sealed record PantryOutput(IReadOnlyList<PantryLocationOutput> Locations);
