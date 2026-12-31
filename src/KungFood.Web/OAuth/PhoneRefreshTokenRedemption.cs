using KungFood.Domain.OAuth;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace KungFood.Web.OAuth;

/// <summary>
/// Stands where OpenIddict redeems a presented token, and skips that for the mobile app's refresh token: the app's own rule decides which of
/// its tokens is replaced, so that a lost answer never signs a phone out (ADR 0678). Every other client and grant is OpenIddict's.
/// </summary>
internal sealed class PhoneRefreshTokenRedemption(
    OpenIddictServerHandlers.RedeemTokenEntry redeemTokenEntry
) : IOpenIddictServerHandler<OpenIddictServerEvents.ProcessSignInContext>
{
    public ValueTask HandleAsync(OpenIddictServerEvents.ProcessSignInContext context) =>
        context.EndpointType is OpenIddictServerEndpointType.Token
        && context.Request.IsRefreshTokenGrantType()
        && context.Request.ClientId == KungFoodApp.ClientId
            ? ValueTask.CompletedTask
            : redeemTokenEntry.HandleAsync(context);
}
