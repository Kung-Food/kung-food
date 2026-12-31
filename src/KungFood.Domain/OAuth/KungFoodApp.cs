namespace KungFood.Domain.OAuth;

/// <summary>The mobile app: the one client the server knows by itself, with no metadata document.</summary>
public static class KungFoodApp
{
    public const string ClientId = "kungfood-app";
    public const string RedirectUri = "dev.kungfood.app:/signed-in";
    public const string DisplayName = "Kung Food";

    public static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromHours(1);

    /// <summary>How long a phone stays signed in without being used.</summary>
    public static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(365);
}
