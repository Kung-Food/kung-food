namespace KungFood.Application.RecipePhotos;

/// <param name="Replaced">True when the recipe had a photo, which is now removed.</param>
/// <param name="From">The picture's final address, after redirects.</param>
public sealed record RecipePhotoCopied(Guid RecipeId, string Title, bool Replaced, Uri From);
