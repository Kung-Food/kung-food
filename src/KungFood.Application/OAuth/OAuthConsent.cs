using KungFood.Domain.AccessTokens;

namespace KungFood.Application.OAuth;

/// <summary>
/// The facts of one consent. The client's name is its own word for itself; the hosts are what the server worked out. <paramref name="PhoneName"/> is
/// set only when our own app asks, and then the rest is empty.
/// </summary>
public sealed record OAuthConsent(
    string ClientHost,
    string ClientName,
    string RedirectHost,
    bool OnlyLoopbackRedirects,
    AccessTokenPermissions Requested,
    IReadOnlyList<OAuthHouseholdChoice> Households,
    string? PhoneName = null
);
