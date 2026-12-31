using KungFood.Domain.OAuth;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace KungFood.DataSources.Postgres.OAuth;

/// <summary>
/// A phone is a valid authorization of the mobile app. Its own columns are written directly; revoking and redeeming go through OpenIddict's
/// managers.
/// </summary>
internal sealed class PhoneSignInRepository(
    KungFoodDbContext db,
    IOpenIddictAuthorizationManager authorizations,
    IOpenIddictTokenManager tokens
) : IPhoneSignInRepository
{
    public Task StartAsync(
        Guid accountId,
        Guid signInId,
        string phoneName,
        CancellationToken cancellationToken = default
    ) =>
        QueryPhones(accountId)
            .Where(g => g.Id == signInId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(g => g.PhoneName, phoneName),
                cancellationToken
            );

    public Task FinishAsync(
        Guid accountId,
        Guid signInId,
        DateTimeOffset usedAt,
        CancellationToken cancellationToken = default
    ) =>
        QueryPhones(accountId)
            .Where(g => g.Id == signInId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(g => g.LastUsedAt, usedAt),
                cancellationToken
            );

    public Task<bool> TryContinueAsync(
        Guid accountId,
        Guid signInId,
        Guid presentedTokenId,
        Guid? givenForTokenId,
        DateTimeOffset usedAt,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
            async () =>
            {
                var subject = accountId.ToString();
                // No join here: EF would put the condition in a subquery, which Postgres does not check again after waiting for another
                // renewal's lock on the row.
                var continued = await db.Set<OAuthGrant>()
                    .Where(g =>
                        g.Id == signInId
                        && g.Subject == subject
                        && g.Status == Statuses.Valid
                        && (
                            g.LastRefreshTokenId == presentedTokenId
                            || g.LastRefreshTokenId == givenForTokenId
                        )
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(g => g.LastRefreshTokenId, presentedTokenId)
                                .SetProperty(g => g.LastUsedAt, usedAt),
                        cancellationToken
                    );
                if (continued == 0)
                    return false;

                if (givenForTokenId is { } replaced)
                    await RedeemTokenAsync(replaced, cancellationToken);
                await db.Set<OAuthToken>()
                    .Where(t => t.Id == presentedTokenId && t.Status == Statuses.Valid)
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(t => t.ExpirationDate, expiresAt.UtcDateTime),
                        cancellationToken
                    );
                return true;
            },
            cancellationToken
        );

    public Task<bool> IsTokenReplacedAsync(
        Guid tokenId,
        CancellationToken cancellationToken = default
    ) =>
        db.Set<OAuthToken>()
            .AsNoTracking()
            .AnyAsync(t => t.Id == tokenId && t.Status == Statuses.Redeemed, cancellationToken);

    public async Task<IReadOnlyList<Phone>> ListAsync(
        Guid accountId,
        DateTimeOffset usedSince,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await QueryPhones(accountId)
                    .Where(g => g.LastUsedAt > usedSince)
                    .OrderByDescending(g => g.LastUsedAt)
                    .Select(g => new
                    {
                        g.Id,
                        g.PhoneName,
                        g.CreationDate,
                        g.LastUsedAt,
                    })
                    .ToListAsync(cancellationToken)
            ).Select(row => new Phone(
                row.Id,
                row.PhoneName ?? PhoneNames.Unnamed,
                new DateTimeOffset(
                    DateTime.SpecifyKind(row.CreationDate ?? DateTime.MinValue, DateTimeKind.Utc)
                ),
                row.LastUsedAt!.Value
            )),
        ];

    public async Task<bool> EndAsync(
        Guid accountId,
        Guid signInId,
        CancellationToken cancellationToken = default
    )
    {
        if (!await QueryPhones(accountId).AnyAsync(g => g.Id == signInId, cancellationToken))
            return false;

        // Only the authorization: every token is refused once it is revoked. Revoking the token rows too would break a renewal that is
        // issuing its new ones at that moment.
        if (
            await authorizations.FindByIdAsync(signInId.ToString(), cancellationToken)
                is { } authorization
            && await authorizations.TryRevokeAsync(authorization, cancellationToken)
        )
            return true;

        // TryRevokeAsync answers false for any failure. Still signed in must not pass for signed out already.
        if (await QueryPhones(accountId).AnyAsync(g => g.Id == signInId, cancellationToken))
            throw new InvalidOperationException("The phone's sign-in could not be revoked.");
        return false;
    }

    private async Task RedeemTokenAsync(Guid tokenId, CancellationToken cancellationToken)
    {
        // Redeeming a revoked token would bring its status back from revoked, so only a valid one is redeemed.
        if (
            await tokens.FindByIdAsync(tokenId.ToString(), cancellationToken) is { } token
            && await tokens.HasStatusAsync(token, Statuses.Valid, cancellationToken)
            && !await tokens.TryRedeemAsync(token, cancellationToken)
        )
            throw new InvalidOperationException(
                "The replaced refresh token could not be redeemed."
            );
    }

    /// <summary>Queries the account's sign-ins of the mobile app that are still good.</summary>
    private IQueryable<OAuthGrant> QueryPhones(Guid accountId)
    {
        var subject = accountId.ToString();
        return db.Set<OAuthGrant>()
            .AsNoTracking()
            .Where(g =>
                g.Subject == subject
                && g.Status == Statuses.Valid
                && g.Application!.ClientId == KungFoodApp.ClientId
            );
    }
}
