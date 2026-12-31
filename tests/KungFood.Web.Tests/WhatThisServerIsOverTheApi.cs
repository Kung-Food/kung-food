using System.Net;

namespace KungFood.Web.Tests;

/// <summary>What anyone is told about this server, so that an app can tell whether it works here.</summary>
public class WhatThisServerIsOverTheApi
{
    private const string Answer = """{"product":"kung-food","apiLevel":1,"oldestAppLevel":1}""";

    private static async Task ExpectTheAnswer(HttpResponseMessage response)
    {
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo(Answer);
        await Assert.That(response.Headers.CacheControl?.ToString()).IsEqualTo("no-store");
    }

    [Test]
    public async Task Someone_signed_out_is_told_the_product_and_the_levels_and_no_version()
    {
        using var site = new EdgeOnlySite();

        await ExpectTheAnswer(await site.CreateClient().GetAsync("/api/server"));
    }

    [Test]
    public async Task An_app_whose_token_is_no_longer_good_is_told_the_same()
    {
        using var site = new EdgeOnlySite(cookieSessions: true);
        var disabled = Guid.NewGuid();
        site.DisableAccount(disabled);
        var ofADisabledAccount = site.CreatePhoneClient(disabled, "disabled-accounts-token");
        var unknown = site.CreatePhoneClient(Guid.NewGuid());
        unknown.DefaultRequestHeaders.Authorization = new("Bearer", "made-up");

        foreach (var client in new[] { ofADisabledAccount, unknown })
            await ExpectTheAnswer(await client.GetAsync("/api/server"));
    }
}
