using OpenIddict.Server;

namespace KungFood.Web.OAuth;

internal static class PhoneRevocationRegistration
{
    public static OpenIddictServerBuilder EndPhoneSignInOnRevocation(
        this OpenIddictServerBuilder server
    ) =>
        server.AddEventHandler<OpenIddictServerEvents.HandleRevocationRequestContext>(b =>
            b.UseScopedHandler<PhoneRevocation>()
                .SetOrder(OpenIddictServerHandlers.Revocation.RevokeToken.Descriptor.Order - 500)
        );
}
