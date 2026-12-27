namespace KungFood.Web.Mcp.Outputs;

/// <param name="Week">The week's Monday, as yyyy-MM-dd.</param>
/// <param name="Aisles">What the recipes need on their own, not counting what the list already holds.</param>
/// <param name="SkippedMealIds">The named meals with no recipe to shop for.</param>
internal sealed record WeekShoppingPreviewOutput(
    string Week,
    IReadOnlyList<WeekShoppingRecipeOutput> Recipes,
    IReadOnlyList<WeekShoppingAisleOutput> Aisles,
    IReadOnlyList<LeftOutFoodOutput> LeftOffInPantry,
    IReadOnlyList<Guid> SkippedMealIds
);
