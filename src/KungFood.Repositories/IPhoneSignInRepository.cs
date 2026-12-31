using KungFood.Domain.OAuth;

namespace KungFood.Repositories;

/// <summary>The sign-ins of the mobile app, one per phone, kept by the authorization server.</summary>
public interface IPhoneSignInRepository
{
    /// <summary>Keeps the phone's name on the sign-in just allowed, which has not been used yet and so is not listed.</summary>
    Task StartAsync(
        Guid accountId,
        Guid signInId,
        string phoneName,
        CancellationToken cancellationToken = default
    );

    /// <summary>Records that the app exchanged the sign-in's code, which makes it a phone signed in.</summary>
    Task FinishAsync(
        Guid accountId,
        Guid signInId,
        DateTimeOffset usedAt,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Records a renewal with the presented token when it is the token used last, or was given for the one used last and so becomes it. The
    /// presented token then expires at <paramref name="expiresAt"/>, and the one it was given for is marked replaced, so that the
    /// authorization server ends the sign-in if that one is used again after its leeway. All in one transaction. False, with nothing
    /// changed, for any other token or a sign-in that has ended.
    /// </summary>
    Task<bool> TryContinueAsync(
        Guid accountId,
        Guid signInId,
        Guid presentedTokenId,
        Guid? givenForTokenId,
        DateTimeOffset usedAt,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken = default
    );

    /// <summary>Whether another refresh token has replaced this one.</summary>
    Task<bool> IsTokenReplacedAsync(Guid tokenId, CancellationToken cancellationToken = default);

    /// <summary>The account's phones still signed in and used after <paramref name="usedSince"/>, the most recently used first.</summary>
    Task<IReadOnlyList<Phone>> ListAsync(
        Guid accountId,
        DateTimeOffset usedSince,
        CancellationToken cancellationToken = default
    );

    /// <summary>Revokes the sign-in, which refuses every token of it. False when the account has no such phone signed in.</summary>
    Task<bool> EndAsync(
        Guid accountId,
        Guid signInId,
        CancellationToken cancellationToken = default
    );
}
