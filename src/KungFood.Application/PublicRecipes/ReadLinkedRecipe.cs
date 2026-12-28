namespace KungFood.Application.PublicRecipes;

/// <summary>Reads the recipe its own public link opens, for a reader who is not signed in. <paramref name="Origin"/> is the site's own address, for the photo's address in the recipe's JSON-LD.</summary>
public sealed record ReadLinkedRecipe(string? Token, string Origin);
