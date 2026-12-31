#pragma warning disable CS1591 // public only so a test can stand in for the reader; not part of the API document

namespace KungFood.Web.OAuth;

/// <summary>What an access token of the mobile app says about who is calling: the member and the phone's sign-in.</summary>
public sealed record PhoneAccess(Guid AccountId, Guid SignInId);
