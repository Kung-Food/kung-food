using KungFood.Domain.Text;

namespace KungFood.Domain.PublicRecipes;

/// <summary>The address of a recipe's own public page.</summary>
public static class PublicRecipeRules
{
    public static string GenerateToken() => UrlSafeToken.Generate();

    public static bool IsToken(string? text) => UrlSafeToken.IsToken(text);

    public static string BuildRecipePath(string token) => $"/r/{token}";
}
