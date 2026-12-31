using OpenIddict.EntityFrameworkCore.Models;

namespace KungFood.DataSources.Postgres.OAuth;

/// <summary>What a member allowed a client: one per consent. The added columns are set for the mobile app's sign-ins only.</summary>
public sealed class OAuthGrant
    : OpenIddictEntityFrameworkCoreAuthorization<Guid, OAuthClient, OAuthToken>
{
    public string? PhoneName { get; set; }

    public DateTimeOffset? LastUsedAt { get; set; }

    public Guid? LastRefreshTokenId { get; set; }
}
