namespace KungFood.Web.Mcp.Outputs;

internal sealed record PantryLocationOutput(string Name, IReadOnlyList<PantryItemOutput> Items);
