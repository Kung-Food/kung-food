namespace KungFood.Web.Mcp.Outputs;

/// <param name="Changed">False when no meal was still to put on the list.</param>
/// <param name="Week">The week's Monday, as yyyy-MM-dd.</param>
/// <param name="SkippedMealIds">The named meals with no recipe to shop for.</param>
/// <param name="List">The list as it now stands; null when nothing was changed.</param>
internal sealed record WeekShoppingAddOutput(
    bool Changed,
    string Week,
    IReadOnlyList<WeekShoppingRecipeOutput> Recipes,
    IReadOnlyList<LeftOutFoodOutput> LeftOffInPantry,
    IReadOnlyList<Guid> SkippedMealIds,
    ShoppingListOutput? List
);
