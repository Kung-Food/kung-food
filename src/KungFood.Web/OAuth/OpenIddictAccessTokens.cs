using System.Security.Claims;
using KungFood.Domain.OAuth;
using Microsoft.AspNetCore.Authentication;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace KungFood.Web.OAuth;

/// <summary>OpenIddict's validation: the reference token, its audience and its authorization entry, all against the stores.</summary>
internal sealed class OpenIddictAccessTokens(OAuthSettings settings) : IOAuthAccessTokens
{
    public async Task<OAuthAccess?> ReadAsync(HttpContext context)
    {
        if (await ValidateTokenAsync(context) is not { } principal)
            return null;

        return
            principal.HasAudience(settings.Resource)
            && Guid.TryParse(principal.GetClaim(Claims.Subject), out var account)
            && Guid.TryParse(principal.GetClaim(OAuthClaims.Household), out var household)
            && int.TryParse(principal.GetClaim(OAuthClaims.Permissions), out var permissions)
            && Guid.TryParse(principal.GetAuthorizationId(), out var authorization)
            && principal.GetPresenters().FirstOrDefault() is { } client
            && Uri.TryCreate(client, UriKind.Absolute, out var clientUri)
            ? new OAuthAccess(account, household, permissions, authorization, clientUri.Host)
            : null;
    }

    public async Task<PhoneAccess?> ReadPhoneAsync(HttpContext context)
    {
        if (await ValidateTokenAsync(context) is not { } principal)
            return null;

        return
            principal.HasAudience(settings.ApiResource)
            && principal.HasPresenter(KungFoodApp.ClientId)
            && Guid.TryParse(principal.GetClaim(Claims.Subject), out var account)
            && Guid.TryParse(principal.GetAuthorizationId(), out var signIn)
            ? new PhoneAccess(account, signIn)
            : null;
    }

    private static async Task<ClaimsPrincipal?> ValidateTokenAsync(HttpContext context)
    {
        var result = await context.AuthenticateAsync(
            OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme
        );
        return result.Succeeded ? result.Principal : null;
    }
}
