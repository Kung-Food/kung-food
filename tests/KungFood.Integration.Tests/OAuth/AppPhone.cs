using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;

namespace KungFood.Integration.Tests.OAuth;

/// <summary>The mobile app on one phone: no cookies, only the tokens it was given.</summary>
internal sealed class AppPhone : IDisposable
{
    public const string ClientId = "kungfood-app";
    public const string RedirectUri = "dev.kungfood.app:/signed-in";

    private readonly HttpClient _http;

    private AppPhone(HttpClient http, OAuthRequest request, string access, string refresh)
    {
        _http = http;
        Request = request;
        Access = access;
        Refresh = refresh;
    }

    public OAuthRequest Request { get; }

    public string Access { get; private set; }

    public string Refresh { get; private set; }

    public static OAuthRequest CreateRequest(string origin, string? phoneName = "Sam's phone") =>
        new(ClientId, origin, RedirectUri) { Resource = origin + "/api", PhoneName = phoneName };

    /// <summary>Has the person, signed in to the browser page, allow the app, and exchanges the code it gets.</summary>
    public static async Task<AppPhone> SignInAsync(
        RunningSystem system,
        OAuthPerson person,
        string? phoneName = "Sam's phone"
    )
    {
        var request = CreateRequest(person.Browser.Origin, phoneName);
        var code = await AllowAsync(person, request);
        var http = new HttpClient { BaseAddress = system.App.GetEndpoint("web", "http") };
        var (access, refresh) = await OAuthFlow.ReadTokensAsync(
            await http.PostAsync("/oauth/token", request.CreateCodeExchangeForm(code))
        );
        return new AppPhone(http, request, access, refresh);
    }

    public static async Task<string> AllowAsync(OAuthPerson person, OAuthRequest request)
    {
        var first = await person.Browser.Get(request.AuthorizePath);
        await Assert.That(first.Headers.Location?.OriginalString ?? "").StartsWith("/consent?");
        var decided = await person.Browser.Post(
            "/api/oauth/consent",
            new { query = request.BuildAuthorizeQuery(), allow = true }
        );
        await Assert.That(decided.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var back = OAuthRequest.Parse(await person.Browser.Get(request.AuthorizePath));
        await Assert.That(back.OriginalString).StartsWith(RedirectUri + "?");
        return OAuthRequest.GetParameter(back, "code")!;
    }

    public Task<HttpResponseMessage> PostRenewalAsync(string refreshToken) =>
        _http.PostAsync("/oauth/token", Request.CreateRefreshForm(refreshToken));

    /// <summary>Renews with the token and returns the pair, without keeping it: the answer the app may lose.</summary>
    public async Task<(string Access, string Refresh)> RenewWithAsync(string refreshToken) =>
        await OAuthFlow.ReadTokensAsync(await PostRenewalAsync(refreshToken));

    /// <summary>Renews with the token the phone holds and keeps the new pair.</summary>
    public async Task RenewAsync() => (Access, Refresh) = await RenewWithAsync(Refresh);

    public void Keep((string Access, string Refresh) pair) => (Access, Refresh) = pair;

    public async Task AssertRenewalRefusedAsync(string refreshToken)
    {
        var response = await PostRenewalAsync(refreshToken);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That((await OAuthRequest.ReadJsonAsync(response)).GetProperty("error").GetString())
            .IsEqualTo("invalid_grant");
    }

    public Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        object? body = null,
        string? bearer = null
    )
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer ?? Access);
        request.Headers.Add("X-KF-Request", "1");
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return _http.SendAsync(request);
    }

    public async Task<HttpStatusCode> ReadHouseholdsStatusAsync(string? bearer = null) =>
        (await SendAsync(HttpMethod.Get, "/api/households", bearer: bearer)).StatusCode;

    public Task<HttpResponseMessage> RevokeAsync(string token) =>
        _http.PostAsync(
            "/oauth/revoke",
            new FormUrlEncodedContent(
                new Dictionary<string, string> { ["token"] = token, ["client_id"] = ClientId }
            )
        );

    /// <summary>Lists the phones the member sees on the account page.</summary>
    public static async Task<List<JsonElement>> ListPhonesAsync(OAuthPerson person)
    {
        var response = await person.Browser.Get("/api/phones");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return [.. (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray()];
    }

    public static async Task<Guid> FindPhoneIdAsync(
        OAuthPerson person,
        string name = "Sam's phone"
    ) =>
        (await ListPhonesAsync(person))
            .Single(p => p.GetProperty("name").GetString() == name)
            .GetProperty("id")
            .GetGuid();

    public void Dispose() => _http.Dispose();
}
