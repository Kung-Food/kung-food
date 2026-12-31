namespace KungFood.Web.OAuth;

/// <summary>The claims of an OAuth grant besides <c>sub</c>, the account's id.</summary>
internal static class OAuthClaims
{
    public const string Household = "kungfood:household";
    public const string Permissions = "kungfood:permissions";

    /// <summary>On the mobile app's refresh tokens, the id of the refresh token each was given for. It is never in an access token.</summary>
    public const string GivenFor = "kungfood:given-for";
}
