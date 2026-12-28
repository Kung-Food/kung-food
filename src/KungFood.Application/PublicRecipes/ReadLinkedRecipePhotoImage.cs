namespace KungFood.Application.PublicRecipes;

/// <summary>Reads one variant of the photo of the recipe a public link opens, by its fixed token such as <c>640.avif</c>.</summary>
public sealed record ReadLinkedRecipePhotoImage(string? Token, string Variant);
