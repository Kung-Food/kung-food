using System.Security.Claims;
using System.Text.Encodings.Web;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Web.OAuth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Wolverine;

namespace KungFood.Web.Auth;

/// <summary>Authenticates the mobile app's access token at <c>/api</c>, asking on every request whether the account may sign in (ADR 0138).</summary>
internal sealed class PhoneAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IMessageBus bus,
    IOAuthAccessTokens tokens
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Phone";

    /// <summary>Holds the id of the phone's sign-in, and marks the principal as the app's.</summary>
    public const string SignInClaim = "kungfood:phone-sign-in";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var access = await tokens.ReadPhoneAsync(Context);
        if (
            access is null
            || (
                await bus.InvokeAsync<Result>(
                    new CheckSignIn(access.AccountId),
                    Context.RequestAborted
                )
            ).IsFailed
        )
            return AuthenticateResult.Fail("The token does not sign in to the API.");

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, access.AccountId.ToString()),
                new Claim(SignInClaim, access.SignInId.ToString()),
            ],
            SchemeName
        );
        return AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)
        );
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        return Task.CompletedTask;
    }
}
