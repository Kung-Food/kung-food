namespace KungFood.Web.Auth;

/// <summary>The authorization policy for an action taken only in a browser: signed in, and not by the mobile app.</summary>
internal static class BrowserSessionPolicy
{
    public const string Name = "BrowserSession";
}
