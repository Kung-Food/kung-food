using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Invitations;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace KungFood.Integration.Tests.OAuth;

/// <summary>The mobile app signing in once, using the API with its token, and being signed out (ADR 0678).</summary>
public class SigningInThePhone
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    private Uri Web => System.App.GetEndpoint("web", "http");

    [Test]
    public async Task A_member_who_allows_it_gives_the_app_a_code_for_an_hour_s_access_and_a_refresh_token()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = AppPhone.CreateRequest(person.Browser.Origin);
        var code = await AppPhone.AllowAsync(person, request);

        var response = await person.Browser.Post(
            "/oauth/token",
            request.CreateCodeExchangeForm(code),
            withRequestHeader: false
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var json = await OAuthRequest.ReadJsonAsync(response);
        await Assert.That(json.GetProperty("expires_in").GetInt32()).IsBetween(3590, 3600);
        await Assert.That(json.GetProperty("scope").GetString()).IsEqualTo("offline_access");
        await Assert.That(json.GetProperty("refresh_token").GetString()).IsNotEmpty();
    }

    [Test]
    public async Task A_member_who_cancels_sends_the_app_access_denied_and_no_phone_is_listed()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = AppPhone.CreateRequest(person.Browser.Origin);
        await person.Browser.Get(request.AuthorizePath);
        await person.Browser.Post(
            "/api/oauth/consent",
            new { query = request.BuildAuthorizeQuery(), allow = false }
        );

        var back = OAuthRequest.Parse(await person.Browser.Get(request.AuthorizePath));

        await Assert.That(back.OriginalString).StartsWith(AppPhone.RedirectUri + "?");
        await Assert.That(OAuthRequest.GetParameter(back, "error")).IsEqualTo("access_denied");
        await Assert.That(OAuthRequest.GetParameter(back, "code")).IsNull();
        await Assert.That(await AppPhone.ListPhonesAsync(person)).IsEmpty();
    }

    [Test]
    public async Task The_token_reads_and_changes_recipes_in_each_of_the_account_s_households_and_in_no_other()
    {
        using var sam = await OAuthPerson.RegisterAsync(System, "Sam");
        using var alex = await OAuthPerson.RegisterAsync(System, "Alex");
        using var kim = await OAuthPerson.RegisterAsync(System, "Kim");
        var invitation = await alex.Browser.Post($"/api/households/{alex.Household}/invitations");
        var token = (await invitation.Content.ReadFromJsonAsync<InvitationBody>())!.Token;
        await sam.Browser.Post("/api/invitations/accept", new { token });
        using var phone = await AppPhone.SignInAsync(System, sam);

        foreach (var household in new[] { sam.Household, alex.Household })
        {
            var recipes = $"/api/households/{household}/recipes";
            var made = await phone.SendAsync(HttpMethod.Post, recipes, new { title = "Stew" });
            await Assert.That(made.StatusCode).IsEqualTo(HttpStatusCode.Created);
            var id = (await made.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("id")
                .GetGuid();
            var changed = await phone.SendAsync(
                HttpMethod.Put,
                $"{recipes}/{id}",
                new { version = 1, title = "Better stew" }
            );
            await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.OK);
            var read = await phone.SendAsync(HttpMethod.Get, $"{recipes}/{id}");
            await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.OK);
        }

        var other = await phone.SendAsync(
            HttpMethod.Get,
            $"/api/households/{kim.Household}/recipes"
        );
        await Assert.That(other.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_live_connection_opens_with_the_token_and_brings_the_notices()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        var notice = new TaskCompletionSource<JsonElement>();
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(Web, $"/api/households/{person.Household}/live"), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.SkipNegotiation = true;
                options.Headers["Authorization"] = $"Bearer {phone.Access}";
            })
            .Build();
        connection.On<JsonElement>("changed", sent => notice.TrySetResult(sent));

        await connection.StartAsync();
        await phone.SendAsync(
            HttpMethod.Post,
            $"/api/households/{person.Household}/shopping-list/items",
            new { text = "oat milk" }
        );

        var received = await notice.Task.WaitAsync(TimeSpan.FromSeconds(15));
        await Assert.That(received.GetProperty("entity").GetString()).IsEqualTo("shopping-list");
    }

    [Test]
    public async Task The_app_s_token_does_not_open_mcp()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);

        var mcp = await McpClient.ListToolsAsync(Web, phone.Access);

        await Assert.That(mcp.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_token_for_mcp_and_a_hand_made_token_do_not_open_the_api()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        var (forMcp, _) = await OAuthFlow.ConnectAsync(
            person,
            new OAuthRequest(
                System.Clients.ServeDocument(Guid.NewGuid().ToString("N"), [OAuthRequest.Redirect]),
                person.Browser.Origin
            )
        );
        var made = await person.Browser.Post(
            $"/api/households/{person.Household}/access-tokens",
            new
            {
                name = "Laptop",
                permissions = Array.Empty<string>(),
                lifetime = "Days30",
            }
        );
        var handMade = (await made.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("secret")
            .GetString()!;

        foreach (var bearer in new[] { forMcp, handMade, phone.Refresh, "nonsense" })
        {
            var response = await phone.SendAsync(HttpMethod.Get, "/api/households", bearer: bearer);

            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
            await Assert.That(response.Headers.WwwAuthenticate.ToString()).IsEqualTo("Bearer");
        }
    }

    [Test]
    public async Task A_second_phone_leaves_the_first_signed_in_and_signing_one_out_leaves_the_other()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var stranger = await OAuthPerson.RegisterAsync(System, "Kim");
        using var first = await AppPhone.SignInAsync(System, person, "Old phone");
        using var second = await AppPhone.SignInAsync(System, person, "New\u202e   phone");
        var firstId = await AppPhone.FindPhoneIdAsync(person, "Old phone");

        var listed = await AppPhone.ListPhonesAsync(person);
        var connections = await person.Browser.Get("/api/oauth/connections");
        var notTheirs = await stranger.Browser.Delete($"/api/phones/{firstId}");
        await Assert.That(await first.ReadHouseholdsStatusAsync()).IsEqualTo(HttpStatusCode.OK);
        var signedOut = await person.Browser.Delete($"/api/phones/{firstId}");

        await Assert
            .That(listed.Select(p => p.GetProperty("name").GetString()!))
            .IsEquivalentTo(["New phone", "Old phone"]);
        await Assert.That(listed[0].GetProperty("name").GetString()).IsEqualTo("New phone");
        await Assert.That(await connections.Content.ReadAsStringAsync()).IsEqualTo("[]");
        await Assert.That(notTheirs.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(signedOut.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(await first.ReadHouseholdsStatusAsync())
            .IsEqualTo(HttpStatusCode.Unauthorized);
        await first.AssertRenewalRefusedAsync(first.Refresh);
        await second.RenewAsync();
        await Assert.That(await second.ReadHouseholdsStatusAsync()).IsEqualTo(HttpStatusCode.OK);
        await Assert.That((await AppPhone.ListPhonesAsync(person)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_phone_s_last_use_is_its_latest_renewal_and_phones_used_last_come_first()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var first = await AppPhone.SignInAsync(System, person, "First");
        using var second = await AppPhone.SignInAsync(System, person, "Second");
        var firstId = await AppPhone.FindPhoneIdAsync(person, "First");
        await SignInRows.AgeAsync(System, firstId, TimeSpan.FromDays(3));

        await first.RenewAsync();

        var listed = await AppPhone.ListPhonesAsync(person);
        await Assert.That(listed[0].GetProperty("name").GetString()).IsEqualTo("First");
        await Assert
            .That(listed[0].GetProperty("lastUsedAt").GetDateTimeOffset())
            .IsGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));
        await Assert
            .That(listed[0].GetProperty("signedInAt").GetDateTimeOffset())
            .IsLessThan(DateTimeOffset.UtcNow.AddDays(-2));
    }

    [Test]
    public async Task A_disabled_account_s_phone_is_refused_at_once_and_its_renewal_ends_the_sign_in()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        var signIn = await AppPhone.FindPhoneIdAsync(person);
        await SignInRows.DisableOwnerAsync(System, signIn);

        await Assert
            .That(await phone.ReadHouseholdsStatusAsync())
            .IsEqualTo(HttpStatusCode.Unauthorized);
        await phone.AssertRenewalRefusedAsync(phone.Refresh);
        await SignInRows.EnableOwnerAsync(System, signIn);
        await Assert
            .That(await phone.ReadHouseholdsStatusAsync())
            .IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_app_signing_out_takes_the_phone_off_the_list_and_refuses_its_tokens()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);

        var revoked = await phone.RevokeAsync(phone.Refresh);

        await Assert.That(revoked.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await AppPhone.ListPhonesAsync(person)).IsEmpty();
        await Assert
            .That(await phone.ReadHouseholdsStatusAsync())
            .IsEqualTo(HttpStatusCode.Unauthorized);
        await phone.AssertRenewalRefusedAsync(phone.Refresh);
    }

    [Test]
    public async Task The_app_is_refused_another_redirect_another_resource_no_proof_key_and_any_write_scope()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var origin = person.Browser.Origin;
        var redirect = new OAuthRequest(AppPhone.ClientId, origin, "dev.kungfood.app:/other")
        {
            Resource = origin + "/api",
        };
        var mcp = AppPhone.CreateRequest(origin);
        mcp.Resource = origin + "/mcp";
        var elsewhere = AppPhone.CreateRequest(origin);
        elsewhere.Resource = "https://elsewhere.example/api";
        var bare = AppPhone.CreateRequest(origin);
        bare.ChallengeMethod = null;
        bare.Challenge = "";
        var writes = AppPhone.CreateRequest(origin);
        writes.Scope = "offline_access shopping:write";
        var metadataClient = new OAuthRequest(
            System.Clients.ServeDocument(Guid.NewGuid().ToString("N"), [OAuthRequest.Redirect]),
            origin
        )
        {
            Resource = origin + "/api",
        };

        foreach (var request in new[] { redirect, mcp, elsewhere, bare, writes, metadataClient })
        {
            var response = await person.Browser.Get(request.AuthorizePath);

            var location = response.Headers.Location?.OriginalString ?? "";
            await Assert.That(location).DoesNotStartWith("/consent");
            await Assert.That(location).DoesNotContain("code=");
            await Assert
                .That(
                    response.StatusCode == HttpStatusCode.BadRequest || location.Contains("error=")
                )
                .IsTrue();
        }
    }

    [Test]
    public async Task A_code_is_not_exchanged_for_the_mcp_resource()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = AppPhone.CreateRequest(person.Browser.Origin);
        var code = await AppPhone.AllowAsync(person, request);

        var response = await person.Browser.Post(
            "/oauth/token",
            request.CreateCodeExchangeForm(code, person.Browser.Origin + "/mcp"),
            withRequestHeader: false
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_sign_in_whose_code_is_never_exchanged_is_not_listed_as_a_phone()
    {
        using var person = await OAuthPerson.RegisterAsync(System);

        await AppPhone.AllowAsync(person, AppPhone.CreateRequest(person.Browser.Origin));

        await Assert.That(await AppPhone.ListPhonesAsync(person)).IsEmpty();
    }

    [Test]
    public async Task A_disabled_account_s_code_is_not_exchanged()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var request = AppPhone.CreateRequest(person.Browser.Origin);
        var code = await AppPhone.AllowAsync(person, request);
        var me = await OAuthRequest.ReadJsonAsync(await person.Browser.Get("/api/auth/me"));
        await SignInRows.DisableAsync(System, me.GetProperty("email").GetString()!);

        using var http = new HttpClient { BaseAddress = Web };
        var response = await http.PostAsync("/oauth/token", request.CreateCodeExchangeForm(code));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That((await OAuthRequest.ReadJsonAsync(response)).GetProperty("error").GetString())
            .IsEqualTo("invalid_grant");
    }

    [Test]
    public async Task Consent_given_for_one_phone_name_does_not_answer_a_request_with_another()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        var shown = AppPhone.CreateRequest(person.Browser.Origin, "Sam's phone");
        await person.Browser.Get(shown.AuthorizePath);
        await person.Browser.Post(
            "/api/oauth/consent",
            new { query = shown.BuildAuthorizeQuery(), allow = true }
        );
        var other = AppPhone.CreateRequest(person.Browser.Origin, "Alex's phone");
        other.Challenge = shown.Challenge;

        var response = await person.Browser.Get(other.AuthorizePath);

        await Assert.That(response.Headers.Location?.OriginalString ?? "").StartsWith("/consent?");
    }

    [Test]
    public async Task Deleting_the_account_ends_its_phone()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        var signIn = await AppPhone.FindPhoneIdAsync(person);
        var me = await OAuthRequest.ReadJsonAsync(await person.Browser.Get("/api/auth/me"));

        var deleted = await person.Browser.Post(
            "/api/auth/account/deletion",
            new { email = me.GetProperty("email").GetString() }
        );

        await Assert.That(deleted.IsSuccessStatusCode).IsTrue();
        await Assert.That(await SignInRows.ReadStatusAsync(System, signIn)).IsNotEqualTo("valid");
        await Assert
            .That(await phone.ReadHouseholdsStatusAsync())
            .IsEqualTo(HttpStatusCode.Unauthorized);
        await phone.AssertRenewalRefusedAsync(phone.Refresh);
    }

    [Test]
    [NotInParallel("oauth-grants-lock")]
    public async Task A_sign_out_that_fails_leaves_the_refresh_token_good_so_it_can_be_tried_again()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        var signIn = await AppPhone.FindPhoneIdAsync(person);
        await SignInRows.BlockEndingAsync(System, signIn);
        HttpResponseMessage failed;
        try
        {
            failed = await phone.RevokeAsync(phone.Refresh);
        }
        finally
        {
            await SignInRows.AllowEndingAsync(System, signIn);
        }

        await Assert.That(failed.IsSuccessStatusCode).IsFalse();
        await phone.RenewAsync();
        await Assert.That((await phone.RevokeAsync(phone.Refresh)).IsSuccessStatusCode).IsTrue();
        await Assert.That(await AppPhone.ListPhonesAsync(person)).IsEmpty();
    }

    [Test]
    [NotInParallel("oauth-grants-lock")]
    public async Task A_sign_out_whose_connection_drops_still_ends_the_sign_in()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        var signIn = await AppPhone.FindPhoneIdAsync(person);
        // Straight to the API: the web resource's proxy need not pass a dropped connection on.
        using var api = new HttpClient { BaseAddress = System.App.GetEndpoint("api", "http") };

        await using (var held = await SignInRows.LockAsync(System, signIn))
        {
            using var dropped = new CancellationTokenSource();
            var revoke = api.PostAsync(
                "/oauth/revoke",
                new FormUrlEncodedContent(
                    new Dictionary<string, string>
                    {
                        ["token"] = phone.Refresh,
                        ["client_id"] = AppPhone.ClientId,
                    }
                ),
                dropped.Token
            );
            await held.WaitForWaiterAsync();
            await dropped.CancelAsync();
            await Assert.That(async () => await revoke).Throws<OperationCanceledException>();
            await Task.Delay(TimeSpan.FromSeconds(1));
        }

        for (var tries = 0; tries < 50; tries++)
        {
            if ((await AppPhone.ListPhonesAsync(person)).Count == 0)
                break;
            await Task.Delay(100);
        }
        await Assert.That(await AppPhone.ListPhonesAsync(person)).IsEmpty();
    }
}
