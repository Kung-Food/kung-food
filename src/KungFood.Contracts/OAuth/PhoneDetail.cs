namespace KungFood.Contracts;

/// <summary>A phone the member is signed in on with the mobile app.</summary>
/// <param name="Id">The sign-in's id, used to sign the phone out.</param>
/// <param name="Name">What the phone called itself when it signed in.</param>
/// <param name="SignedInAt">When it signed in.</param>
/// <param name="LastUsedAt">When the app last renewed its sign-in, which it does at least hourly while used.</param>
public sealed record PhoneDetail(
    Guid Id,
    string Name,
    DateTimeOffset SignedInAt,
    DateTimeOffset LastUsedAt
);
