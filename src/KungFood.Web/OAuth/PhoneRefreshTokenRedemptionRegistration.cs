using OpenIddict.Server;

namespace KungFood.Web.OAuth;

internal static class PhoneRefreshTokenRedemptionRegistration
{
    /// <summary>Replaces OpenIddict's handler that redeems a presented token with ours, which calls it for everything but the app's refresh.</summary>
    public static OpenIddictServerBuilder LeavePhoneRefreshTokensUnredeemed(
        this OpenIddictServerBuilder server
    )
    {
        server.RemoveEventHandler(OpenIddictServerHandlers.RedeemTokenEntry.Descriptor);
        // Removing the handler removed its service too, and ours takes it.
        server.Services.AddScoped<OpenIddictServerHandlers.RedeemTokenEntry>();
        return server.AddEventHandler<OpenIddictServerEvents.ProcessSignInContext>(b =>
            b.AddFilter<OpenIddictServerHandlerFilters.RequireDegradedModeDisabled>()
                .AddFilter<OpenIddictServerHandlerFilters.RequireTokenStorageEnabled>()
                .UseScopedHandler<PhoneRefreshTokenRedemption>()
                .SetOrder(OpenIddictServerHandlers.RedeemTokenEntry.Descriptor.Order)
        );
    }
}
