namespace KungFood.Application.OAuth;

/// <summary>What the member is asked to allow: who asks, where the answer goes, what was asked for and the households to choose from. <paramref name="PhoneName"/> is what our own app says its phone is called.</summary>
public sealed record GetOAuthConsent(
    Guid AccountId,
    string ClientId,
    string RedirectUri,
    string? Scope,
    string? PhoneName = null
);
