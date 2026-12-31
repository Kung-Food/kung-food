using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Households;
using KungFood.Contracts;
using KungFood.Domain.Accounts;
using KungFood.Domain.Households;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Web.Tests;

/// <summary>Which requests the mobile app's token signs in, and what it is refused for needing a browser.</summary>
public partial class TheAppsTokenOverTheApi
{
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Household = Guid.NewGuid();

    private static readonly string[] BrowserOnly =
    [
        "SetPassword",
        "RemovePassword",
        "SignOut",
        "GetOwnAccountDeletionPreview",
        "DeleteOwnAccount",
        "GetSignInMethods",
        "UnlinkExternalLogin",
        "BeginGoogleLink",
        "FinishGoogleLink",
        "GetOAuthConsent",
        "AnswerOAuthConsent",
        "ListOAuthConnections",
        "EndOAuthConnection",
        "ListPhones",
        "SignOutPhone",
        "MakeOwner",
        "StepDown",
        "GetHouseholdDeletionPreview",
        "DeleteOwnHousehold",
        "ListAccessTokens",
        "MakeAccessToken",
        "RevokeAccessToken",
        "GetHouseholdModelKey",
        "SaveHouseholdModelKey",
        "RemoveHouseholdModelKey",
        "TestHouseholdModelKey",
    ];

    [GeneratedRegex(@"\{(\w+)[^}]*\}")]
    private static partial Regex MatchRouteParameter();

    private static EdgeOnlySite CreateSite() => new(cookieSessions: true);

    private static async Task ExpectProblem(HttpResponseMessage response, int status, string slug)
    {
        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    private static List<(string Name, HttpMethod Method, string Path)> ListBrowserOnlyEndpoints(
        EdgeOnlySite site
    ) =>
        [
            .. site
                .Services.GetRequiredService<EndpointDataSource>()
                .Endpoints.OfType<RouteEndpoint>()
                .Where(e =>
                    e.Metadata.GetOrderedMetadata<IAuthorizeData>()
                        .Any(a => a.Policy == BrowserSessionPolicy.Name)
                )
                .Select(e =>
                    (
                        e.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName,
                        new HttpMethod(
                            e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single()
                        ),
                        MatchRouteParameter()
                            .Replace(e.RoutePattern.RawText!, parameter =>
                                parameter.Groups[1].Value == "householdId"
                                    ? Household.ToString()
                                    : Guid.NewGuid().ToString()
                            )
                    )
                ),
        ];

    [Test]
    public async Task Every_action_that_needs_a_browser_refuses_the_app_with_browser_session_needed()
    {
        using var site = CreateSite();
        site.AddMember(Sam, Household);
        var client = site.CreatePhoneClient(Sam);
        var endpoints = ListBrowserOnlyEndpoints(site);

        await Assert.That(endpoints.Select(e => e.Name)).IsEquivalentTo(BrowserOnly);
        foreach (var (name, method, path) in endpoints)
        {
            using var request = new HttpRequestMessage(method, "/" + path.TrimStart('/'));
            if (method != HttpMethod.Get)
                request.Content = JsonContent.Create(new { });
            var response = await client.SendAsync(request);

            await Assert
                .That(response.StatusCode)
                .IsEqualTo(HttpStatusCode.Forbidden)
                .Because(name);
            await ExpectProblem(response, 403, "browser-session-needed");
        }
    }

    [Test]
    public async Task A_household_the_member_is_not_in_is_still_a_404_where_a_browser_is_needed()
    {
        using var site = CreateSite();

        var response = await site.CreatePhoneClient(Sam)
            .GetAsync($"/api/households/{Household}/access-tokens");

        await ExpectProblem(response, 404, "no-such-household");
    }

    [Test]
    public async Task An_admin_s_phone_gets_the_404_everyone_else_gets_at_admin()
    {
        using var site = CreateSite();
        site.MakeInstanceAdmin(Sam);

        var response = await site.CreatePhoneClient(Sam).GetAsync("/api/admin/overview");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_token_signs_the_account_in_to_the_rest_of_the_api()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<ListHouseholds>(q => q.AccountId == Sam)
            .RespondWith(Result.Ok<IReadOnlyList<Household>>([]));

        var response = await site.CreatePhoneClient(Sam).GetAsync("/api/households");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(site.FindSent<CheckSignIn>().Single().AccountId).IsEqualTo(Sam);
    }

    [Test]
    public async Task A_write_by_the_app_needs_the_request_header_too()
    {
        using var site = CreateSite();
        var client = site.CreatePhoneClient(Sam);
        client.DefaultRequestHeaders.Remove("X-KF-Request");

        var response = await client.PostAsync("/api/households", null);

        await ExpectProblem(response, 400, "missing-request-header");
    }

    [Test]
    public async Task A_bad_token_or_a_disabled_account_s_is_a_401_that_asks_for_a_bearer_and_never_a_redirect()
    {
        using var site = CreateSite();
        var disabled = Guid.NewGuid();
        site.DisableAccount(disabled);
        var good = site.CreatePhoneClient(disabled, "disabled-accounts-token");
        var bad = site.CreatePhoneClient(Sam);
        bad.DefaultRequestHeaders.Authorization = new("Bearer", "made-up");

        foreach (var client in new[] { good, bad })
        {
            var response = await client.GetAsync("/api/households");

            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
            await Assert.That(response.Headers.WwwAuthenticate.ToString()).IsEqualTo("Bearer");
            await Assert.That(response.Headers.Location).IsNull();
        }
    }

    [Test]
    public async Task A_request_with_a_session_cookie_is_judged_by_the_cookie_and_not_by_the_bearer_beside_it()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<StartRegistration>(_ => true)
            .RespondWith(Result.Ok(new Account(Sam, "sam@example.com", "Sam")));
        site.Bus.WhenInvokedMessageOf<RegisterAccountWithPassword>(_ => true)
            .RespondWith(Result.Ok());
        var registered = await site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/register/password",
                new PasswordRegistration("sam@example.com", "Sam", "correct horse battery")
            );
        var cookie = registered
            .Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith("kf.session="))
            .Split(';')[0];
        site.Bus.WhenInvokedMessageOf<ListHouseholds>(_ => true)
            .RespondWith(Result.Ok<IReadOnlyList<Household>>([]));
        var phone = site.CreatePhoneClient(Guid.NewGuid());

        async Task<HttpResponseMessage> SendAsync(string path, string sentCookie)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Add("Cookie", sentCookie);
            return await phone.SendAsync(request);
        }

        var asBrowser = await SendAsync("/api/households", cookie);
        var browserOnly = await SendAsync("/api/phones", cookie);
        var forged = await SendAsync("/api/households", "kf.session=forged");

        await Assert.That(asBrowser.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(site.FindSent<ListHouseholds>().Single().AccountId).IsEqualTo(Sam);
        await Assert.That(browserOnly.StatusCode).IsNotEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(forged.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(forged.Headers.WwwAuthenticate.ToString()).IsEmpty();
    }
}
