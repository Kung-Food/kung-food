#pragma warning disable CS1591 // public only so a test can stand in for the reader; not part of the API document

namespace KungFood.Web.OAuth;

/// <summary>Reads the OAuth access token a request carries, if it is a good one. Each method accepts only the tokens of its own audience.</summary>
public interface IOAuthAccessTokens
{
    /// <summary>Null when there is no such token, or it is expired, revoked, of a revoked grant or for another audience.</summary>
    Task<OAuthAccess?> ReadAsync(HttpContext context);

    /// <summary>Null unless the token is a good one the mobile app was given for <c>/api</c>.</summary>
    Task<PhoneAccess?> ReadPhoneAsync(HttpContext context);
}
