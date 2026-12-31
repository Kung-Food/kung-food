using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.OAuth;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.OAuth;

namespace KungFood.Web.Tests;

/// <summary>
/// The member's phones and the consent for the mobile app, with each answer a handler can give stubbed at the bus. Signing in, renewing and
/// signing out are tested on the real system in KungFood.Integration.Tests/OAuth.
/// </summary>
public class PhonesOverTheApi
{
    private static readonly Guid Sam = Guid.NewGuid();
    private const string ConsentUrl =
        "/api/oauth/consent?clientId=kungfood-app&redirectUri=dev.kungfood.app%3A%2Fsigned-in&scope=offline_access&phoneName=Sam%27s%20phone";
    private const string Query =
        "response_type=code&client_id=kungfood-app&redirect_uri=dev.kungfood.app%3A%2Fsigned-in&phone_name=Sam%27s%20phone";

    private static async Task ExpectProblem(HttpResponseMessage response, int status, string slug)
    {
        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    [Test]
    public async Task The_consent_for_the_app_names_the_phone_and_offers_no_household_or_permission()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<GetOAuthConsent>(q =>
                q.AccountId == Sam
                && q.ClientId == "kungfood-app"
                && q.RedirectUri == "dev.kungfood.app:/signed-in"
                && q.PhoneName == "Sam's phone"
            )
            .RespondWith(
                Result.Ok(
                    new OAuthConsent(
                        "",
                        "",
                        "",
                        false,
                        AccessTokenPermissions.ReadOnly,
                        [],
                        "Sam's phone"
                    )
                )
            );

        var response = await site.CreateClient(Sam).GetAsync(ConsentUrl);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(body.GetProperty("phoneName").GetString()).IsEqualTo("Sam's phone");
        await Assert.That(body.GetProperty("households").GetArrayLength()).IsEqualTo(0);
        await Assert.That(body.GetProperty("requested").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    public async Task Allowing_the_app_with_no_household_is_a_204_with_the_consent_cookie()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<DecideOAuthConsent>(c =>
                c.ClientId == "kungfood-app" && c.Allow && c.HouseholdId == null
            )
            .RespondWith(
                Result.Ok(
                    new OAuthDecision(
                        true,
                        null,
                        AccessTokenPermissions.ReadOnly,
                        ["offline_access"]
                    )
                )
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync("/api/oauth/consent", new { query = Query, allow = true });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(
                response.Headers.GetValues("Set-Cookie").Any(c => c.StartsWith("kf.oauth-consent="))
            )
            .IsTrue();
    }

    [Test]
    public async Task The_phones_are_the_member_s_own_with_their_name_and_when_they_signed_in_and_were_used()
    {
        using var site = new EdgeOnlySite();
        var id = Guid.NewGuid();
        var signedIn = new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);
        var used = new DateTimeOffset(2026, 12, 29, 18, 0, 0, TimeSpan.Zero);
        site.Bus.WhenInvokedMessageOf<ListPhones>(q => q.AccountId == Sam)
            .RespondWith(
                Result.Ok<IReadOnlyList<Phone>>([new Phone(id, "Sam's phone", signedIn, used)])
            );

        var response = await site.CreateClient(Sam).GetAsync("/api/phones");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var row = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .Single();
        await Assert.That(row.GetProperty("id").GetGuid()).IsEqualTo(id);
        await Assert.That(row.GetProperty("name").GetString()).IsEqualTo("Sam's phone");
        await Assert.That(row.GetProperty("signedInAt").GetDateTimeOffset()).IsEqualTo(signedIn);
        await Assert.That(row.GetProperty("lastUsedAt").GetDateTimeOffset()).IsEqualTo(used);
    }

    [Test]
    public async Task Signing_a_phone_out_is_a_204_and_one_the_member_does_not_have_is_a_404_problem()
    {
        using var site = new EdgeOnlySite();
        var mine = Guid.NewGuid();
        var theirs = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<SignOutPhone>(c => c.AccountId == Sam && c.PhoneId == mine)
            .RespondWith(Result.Ok());
        site.Bus.WhenInvokedMessageOf<SignOutPhone>(c => c.PhoneId == theirs)
            .RespondWith(Result.Fail(new NoSuchPhone()));

        var signedOut = await site.CreateClient(Sam).DeleteAsync($"/api/phones/{mine}");
        var missing = await site.CreateClient(Sam).DeleteAsync($"/api/phones/{theirs}");

        await Assert.That(signedOut.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await ExpectProblem(missing, 404, "no-such-phone");
    }

    [Test]
    public async Task The_phones_need_a_signed_in_member_and_a_write_needs_the_request_header()
    {
        using var site = new EdgeOnlySite();
        var id = Guid.NewGuid();
        var noHeader = site.CreateClient(Sam);
        noHeader.DefaultRequestHeaders.Remove("X-KF-Request");

        var list = await site.CreateClient().GetAsync("/api/phones");
        var signOut = await site.CreateClient().DeleteAsync($"/api/phones/{id}");
        var forged = await noHeader.DeleteAsync($"/api/phones/{id}");

        await Assert.That(list.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(signOut.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(forged.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(0);
    }
}
