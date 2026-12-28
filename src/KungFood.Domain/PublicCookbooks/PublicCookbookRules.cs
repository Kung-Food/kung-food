using KungFood.Domain.Text;

namespace KungFood.Domain.PublicCookbooks;

/// <summary>The addresses of a cookbook's public page.</summary>
public static class PublicCookbookRules
{
    public static string GenerateToken() => UrlSafeToken.Generate();

    public static bool IsToken(string? text) => UrlSafeToken.IsToken(text);

    public static string BuildCookbookPath(string token) => $"/c/{token}";

    public static string BuildRecipePath(string token, Guid recipeId) => $"/c/{token}/{recipeId}";
}
