namespace KungFood.Web.Mcp.Outputs;

/// <param name="Replaced">True when the recipe had a photo, which is now removed.</param>
/// <param name="From">The address the picture came from.</param>
/// <param name="RecipeUrl">The recipe's page in the app.</param>
internal sealed record RecipePhotoOutput(
    Guid RecipeId,
    string Title,
    bool Replaced,
    string From,
    string RecipeUrl
);
