namespace KungFood.Application.OAuth;

/// <summary>
/// Asks whether the phone may renew its sign-in with the refresh token <paramref name="PresentedTokenId"/>, which was given for
/// <paramref name="GivenForTokenId"/>, or for the code of the sign-in when that is null.
/// </summary>
public sealed record ContinuePhoneSignIn(
    Guid AccountId,
    Guid SignInId,
    Guid PresentedTokenId,
    Guid? GivenForTokenId
);
