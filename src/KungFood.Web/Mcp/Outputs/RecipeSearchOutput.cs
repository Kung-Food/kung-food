namespace KungFood.Web.Mcp.Outputs;

/// <param name="Count">How many recipes this answer lists.</param>
/// <param name="Total">How many recipes were found, on every page together.</param>
/// <param name="NextOffset">The offset that reads the next page; null when this answer reaches the end.</param>
/// <param name="Recipes">The recipes, best match first when there was a query, otherwise by title.</param>
internal sealed record RecipeSearchOutput(
    int Count,
    int Total,
    int? NextOffset,
    IReadOnlyList<RecipeHitOutput> Recipes
);
