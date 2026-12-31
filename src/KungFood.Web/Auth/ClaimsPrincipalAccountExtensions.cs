using System.Security.Claims;

namespace KungFood.Web.Auth;

internal static class ClaimsPrincipalAccountExtensions
{
    public static Guid? FindAccountId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>Whether the mobile app's token signed the request in, not a browser's session.</summary>
    public static bool IsSignedInByPhone(this ClaimsPrincipal user) =>
        user.HasClaim(claim => claim.Type == PhoneAuthenticationHandler.SignInClaim);

    /// <summary>The signed-in account's id. Only an action carrying a policy that requires sign-in has one.</summary>
    public static Guid GetAccountId(this ClaimsPrincipal user) =>
        user.FindAccountId()
        ?? throw new InvalidOperationException(
            $"No account: the action needs [Authorize(Policy = \"{SignedInPolicy.Name}\")]."
        );
}
