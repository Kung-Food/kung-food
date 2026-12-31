using KungFood.Web.OAuth;
using Microsoft.AspNetCore.Http;

namespace KungFood.Web.Tests;

/// <summary>No assistant's token is good; a phone's is good when the test said which bearer it is.</summary>
internal sealed class StandInAccessTokens : IOAuthAccessTokens
{
    public Dictionary<string, PhoneAccess> Phones { get; } = [];

    public Task<OAuthAccess?> ReadAsync(HttpContext context) => Task.FromResult<OAuthAccess?>(null);

    public Task<PhoneAccess?> ReadPhoneAsync(HttpContext context) =>
        Task.FromResult(
            context.Request.Headers.Authorization.ToString() is { Length: > 7 } header
                ? Phones.GetValueOrDefault(header[7..])
                : null
        );
}
