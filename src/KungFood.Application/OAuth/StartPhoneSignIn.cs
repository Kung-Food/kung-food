namespace KungFood.Application.OAuth;

/// <summary>Notes that the consent just given was for a phone, and what it is called. It is not signed in until its code is exchanged.</summary>
public sealed record StartPhoneSignIn(Guid AccountId, Guid SignInId, string? PhoneName);
