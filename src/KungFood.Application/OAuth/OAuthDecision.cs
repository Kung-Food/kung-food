using KungFood.Domain.AccessTokens;

namespace KungFood.Application.OAuth;

/// <summary>What a consent came to. For a denial the rest is empty, and our own app is allowed no household.</summary>
public sealed record OAuthDecision(
    bool Allowed,
    Guid? HouseholdId,
    AccessTokenPermissions Permissions,
    IReadOnlyList<string> Scopes
)
{
    public static OAuthDecision Denied { get; } =
        new(false, null, AccessTokenPermissions.ReadOnly, []);
}
