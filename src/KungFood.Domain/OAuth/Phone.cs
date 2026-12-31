namespace KungFood.Domain.OAuth;

/// <summary>A phone the app is signed in on.</summary>
public sealed record Phone(
    Guid Id,
    string Name,
    DateTimeOffset SignedInAt,
    DateTimeOffset LastUsedAt
);
