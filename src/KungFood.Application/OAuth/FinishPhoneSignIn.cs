namespace KungFood.Application.OAuth;

/// <summary>The app exchanges its code: asks whether the account may sign in, and if so the phone is signed in now.</summary>
public sealed record FinishPhoneSignIn(Guid AccountId, Guid SignInId);
