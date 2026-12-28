namespace KungFood.Domain.PublicRecipes;

/// <summary>A recipe's public link while it is on. <paramref name="Token"/> is the secret in the address itself.</summary>
public sealed record PublicRecipeLink(Guid RecipeId, string Token, DateTimeOffset CreatedAt);
