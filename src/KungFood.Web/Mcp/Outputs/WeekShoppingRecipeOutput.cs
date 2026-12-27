namespace KungFood.Web.Mcp.Outputs;

/// <param name="Scale">The exact sum of the scales of the meals that count, a whole number or a fraction such as 3/2.</param>
/// <param name="Days">The days of those meals, as yyyy-MM-dd.</param>
/// <param name="Replaced">Whether the list's earlier share of the recipe was replaced; in a preview, whether it would be.</param>
internal sealed record WeekShoppingRecipeOutput(
    Guid RecipeId,
    string Title,
    string Scale,
    IReadOnlyList<string> Days,
    bool Replaced
);
