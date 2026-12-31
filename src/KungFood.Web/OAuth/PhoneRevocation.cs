using FluentResults;
using KungFood.Application.OAuth;
using KungFood.Domain.OAuth;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using Wolverine;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace KungFood.Web.OAuth;

/// <summary>
/// When the mobile app revokes its refresh token it is signing out, so the whole sign-in ends and the phone leaves the list. It runs before
/// OpenIddict revokes the token, so a failure leaves the token good to try again with, and it goes on when the connection drops.
/// </summary>
internal sealed class PhoneRevocation(IMessageBus bus)
    : IOpenIddictServerHandler<OpenIddictServerEvents.HandleRevocationRequestContext>
{
    public async ValueTask HandleAsync(
        OpenIddictServerEvents.HandleRevocationRequestContext context
    )
    {
        if (
            context.Transaction.Request?.ClientId != KungFoodApp.ClientId
            || context.GenericTokenPrincipal is not { } principal
            || !principal.HasTokenType(TokenTypeIdentifiers.RefreshToken)
            || !Guid.TryParse(principal.GetClaim(Claims.Subject), out var account)
            || !Guid.TryParse(principal.GetAuthorizationId(), out var signIn)
        )
            return;

        await bus.InvokeAsync<Result>(new SignOutPhone(account, signIn), CancellationToken.None);
    }
}
