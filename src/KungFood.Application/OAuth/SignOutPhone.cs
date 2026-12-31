namespace KungFood.Application.OAuth;

/// <summary>Ends the sign-in of one of the account's phones; its tokens stop working at once.</summary>
public sealed record SignOutPhone(Guid AccountId, Guid PhoneId);
