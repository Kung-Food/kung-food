using System.Security.Claims;
using FluentResults;
using KungFood.Application.OAuth;
using KungFood.Domain.OAuth;
using KungFood.Web.OAuth;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using Wolverine;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace KungFood.Web.Controllers;

/// <summary>The token endpoint of the OAuth server, after OpenIddict has checked the code or refresh token, the client and the proof key.</summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route(OAuthPaths.Token)]
[AllowAnonymous]
public sealed class OAuthTokenController(
    IMessageBus bus,
    IOpenIddictAuthorizationManager authorizations,
    IOpenIddictTokenManager tokens
) : ControllerBase
{
    /// <summary>Gives tokens for a code, or new ones for a refresh token.</summary>
    /// <response code="200">The tokens.</response>
    /// <response code="400">The request is refused, in the OAuth error format.</response>
    [HttpPost(Name = "ExchangeOAuthGrant")]
    [Consumes("application/x-www-form-urlencoded")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Exchange(CancellationToken cancellationToken)
    {
        var request = HttpContext.GetOpenIddictServerRequest()!;
        var principal = (
            await HttpContext.AuthenticateAsync(
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
            )
        ).Principal!;

        if (request.GetResources().Except(principal.GetResources()).Any())
            return Refuse(Errors.InvalidTarget, "The resource is not the one that was granted.");

        if (request.ClientId == KungFoodApp.ClientId)
            return await ExchangeForPhoneAsync(request, principal, cancellationToken);

        if (
            !Guid.TryParse(principal.GetClaim(Claims.Subject), out var account)
            || !Guid.TryParse(principal.GetClaim(OAuthClaims.Household), out var household)
            || (
                await bus.InvokeAsync<Result>(
                    new CheckOAuthGrant(account, household),
                    cancellationToken
                )
            ).IsFailed
        )
        {
            await RevokeAsync(principal);
            return Refuse(Errors.InvalidGrant, "The member no longer belongs to the household.");
        }

        principal.SetDestinations(OAuthAuthorizationController.GetClaimDestinations);
        return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    /// <summary>The mobile app's tokens are for the account, so no household is checked; a renewal is judged by which token it presents.</summary>
    private async Task<IActionResult> ExchangeForPhoneAsync(
        OpenIddictRequest request,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken
    )
    {
        var account = Guid.Parse(principal.GetClaim(Claims.Subject)!);
        if (request.IsRefreshTokenGrantType())
        {
            var presented = Guid.Parse(principal.GetTokenId()!);
            var continued = await bus.InvokeAsync<Result>(
                new ContinuePhoneSignIn(
                    account,
                    Guid.Parse(principal.GetAuthorizationId()!),
                    presented,
                    Guid.TryParse(principal.GetClaim(OAuthClaims.GivenFor), out var givenFor)
                        ? givenFor
                        : null
                ),
                cancellationToken
            );
            if (continued.IsFailed)
                return Refuse(
                    Errors.InvalidGrant,
                    continued.Errors[0] is PhoneSignInRefused
                        ? "The refresh token was replaced."
                        : "The account may not sign in."
                );
            principal.SetClaim(OAuthClaims.GivenFor, presented.ToString());
        }
        else if (
            (
                await bus.InvokeAsync<Result>(
                    new FinishPhoneSignIn(account, Guid.Parse(principal.GetAuthorizationId()!)),
                    cancellationToken
                )
            ).IsFailed
        )
        {
            await RevokeAsync(principal);
            return Refuse(Errors.InvalidGrant, "The account may not sign in.");
        }

        principal.SetDestinations(OAuthAuthorizationController.GetClaimDestinations);
        return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private async Task RevokeAsync(ClaimsPrincipal principal)
    {
        if (principal.GetAuthorizationId() is not { } id)
            return;
        if (await authorizations.FindByIdAsync(id) is { } authorization)
            await authorizations.TryRevokeAsync(authorization);
        await tokens.RevokeByAuthorizationIdAsync(id);
    }

    private ForbidResult Refuse(string error, string description) =>
        Forbid(
            new AuthenticationProperties(
                new Dictionary<string, string?>
                {
                    [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
                    [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description,
                }
            ),
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );
}
