using KungFood.Domain.OAuth;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace KungFood.Web.OAuth;

/// <summary>
/// Keeps a client's application row in step with its metadata document: created on first sight, updated when the document changed.
/// </summary>
internal sealed class ClientRegistration(
    IOpenIddictApplicationManager applications,
    OAuthSettings settings
)
{
    public const int MaxClients = 500;

    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>False when the client could not be kept because the server already knows the most clients it will.</summary>
    public Task<bool> EnsureClientAsync(
        ClientMetadataDocument document,
        CancellationToken cancellationToken
    ) => KeepAsync(BuildDescriptor(document), limited: true, cancellationToken);

    /// <summary>Keeps the mobile app's row, which does not count towards the most clients and is never refused for it.</summary>
    public Task EnsureKungFoodAppAsync(CancellationToken cancellationToken) =>
        KeepAsync(BuildKungFoodAppDescriptor(), limited: false, cancellationToken);

    private async Task<bool> KeepAsync(
        OpenIddictApplicationDescriptor wanted,
        bool limited,
        CancellationToken cancellationToken
    )
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            var existing = await applications.FindByClientIdAsync(
                wanted.ClientId!,
                cancellationToken
            );
            if (existing is null)
            {
                if (limited && await CountMetadataClientsAsync(cancellationToken) >= MaxClients)
                    return false;
                try
                {
                    await applications.CreateAsync(wanted, cancellationToken);
                    return true;
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    existing = await applications.FindByClientIdAsync(
                        wanted.ClientId!,
                        cancellationToken
                    );
                    if (existing is null)
                        throw;
                }
            }

            if (await DiffersAsync(existing!, wanted, cancellationToken))
                await applications.UpdateAsync(existing!, wanted, cancellationToken);
            return true;
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task<long> CountMetadataClientsAsync(CancellationToken cancellationToken)
    {
        var app = await applications.FindByClientIdAsync(KungFoodApp.ClientId, cancellationToken);
        return await applications.CountAsync(cancellationToken) - (app is null ? 0 : 1);
    }

    private async Task<bool> DiffersAsync(
        object existing,
        OpenIddictApplicationDescriptor wanted,
        CancellationToken cancellationToken
    )
    {
        var current = new OpenIddictApplicationDescriptor();
        await applications.PopulateAsync(current, existing, cancellationToken);
        return current.DisplayName != wanted.DisplayName
            || current.ApplicationType != wanted.ApplicationType
            || !current.RedirectUris.SetEquals(wanted.RedirectUris)
            || !current.Permissions.SetEquals(wanted.Permissions);
    }

    private OpenIddictApplicationDescriptor BuildDescriptor(ClientMetadataDocument document)
    {
        var descriptor = BuildPublicClient(
            document.ClientId,
            document.ClientName,
            document.AllRedirectsAreLoopback ? ApplicationTypes.Native : ApplicationTypes.Web,
            settings.Resource,
            OAuthScopes.Supported
        );
        foreach (var uri in document.RedirectUris)
            descriptor.RedirectUris.Add(new Uri(uri));
        return descriptor;
    }

    private OpenIddictApplicationDescriptor BuildKungFoodAppDescriptor()
    {
        var descriptor = BuildPublicClient(
            KungFoodApp.ClientId,
            KungFoodApp.DisplayName,
            ApplicationTypes.Native,
            settings.ApiResource,
            [OAuthScopes.OfflineAccess]
        );
        descriptor.RedirectUris.Add(new Uri(KungFoodApp.RedirectUri));
        return descriptor;
    }

    private static OpenIddictApplicationDescriptor BuildPublicClient(
        string clientId,
        string name,
        string applicationType,
        string resource,
        IEnumerable<string> scopes
    )
    {
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            DisplayName = name,
            ClientType = ClientTypes.Public,
            ApplicationType = applicationType,
            ConsentType = ConsentTypes.Explicit,
        };
        descriptor.Permissions.UnionWith([
            Permissions.Endpoints.Authorization,
            Permissions.Endpoints.Token,
            Permissions.Endpoints.Revocation,
            Permissions.GrantTypes.AuthorizationCode,
            Permissions.GrantTypes.RefreshToken,
            Permissions.ResponseTypes.Code,
            Permissions.Prefixes.Resource + resource,
            .. scopes.Select(s => Permissions.Prefixes.Scope + s),
        ]);
        return descriptor;
    }
}
