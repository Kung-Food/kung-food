using System.Net;

namespace KungFood.Integration.Tests.OAuth;

/// <summary>How a phone stays signed in, and when two holders of one sign-in end it (ADR 0678).</summary>
public class RenewingAPhonesSignIn
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    private async Task AgeAsync(OAuthPerson person, TimeSpan by) =>
        await SignInRows.AgeAsync(System, await AppPhone.FindPhoneIdAsync(person), by);

    private static async Task AssertSignedOutAsync(
        AppPhone phone,
        params (string Access, string Refresh)[] pairs
    )
    {
        foreach (var (access, refresh) in pairs)
        {
            await phone.AssertRenewalRefusedAsync(refresh);
            await Assert
                .That(await phone.ReadHouseholdsStatusAsync(access))
                .IsEqualTo(HttpStatusCode.Unauthorized);
        }
    }

    [Test]
    public async Task A_phone_unused_for_11_months_renews_and_one_unused_for_a_year_and_a_day_does_not()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);

        await AgeAsync(person, TimeSpan.FromDays(335));
        await phone.RenewAsync();
        await Assert.That(await phone.ReadHouseholdsStatusAsync()).IsEqualTo(HttpStatusCode.OK);
        await AgeAsync(person, TimeSpan.FromDays(366));

        await phone.AssertRenewalRefusedAsync(phone.Refresh);
        await Assert.That(await AppPhone.ListPhonesAsync(person)).IsEmpty();
    }

    [Test]
    public async Task A_renewal_whose_answer_was_lost_is_repeated_a_day_later_and_lost_again_and_the_phone_stays_signed_in()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        await phone.RenewAsync();
        var held = phone.Refresh;

        await phone.RenewWithAsync(held);
        await AgeAsync(person, TimeSpan.FromDays(1));
        await phone.RenewWithAsync(held);
        await AgeAsync(person, TimeSpan.FromDays(1));
        phone.Keep(await phone.RenewWithAsync(held));
        await phone.RenewAsync();
        await AgeAsync(person, TimeSpan.FromMinutes(1));
        await phone.RenewAsync();

        await Assert.That(await phone.ReadHouseholdsStatusAsync()).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_first_renewal_s_answer_can_be_lost_too()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        var fromTheCode = phone.Refresh;

        await phone.RenewWithAsync(fromTheCode);
        await AgeAsync(person, TimeSpan.FromDays(1));
        phone.Keep(await phone.RenewWithAsync(fromTheCode));
        await phone.RenewAsync();
    }

    [Test]
    public async Task A_replaced_token_within_30_seconds_is_refused_and_the_sign_in_goes_on()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        var replaced = phone.Refresh;
        await phone.RenewAsync();
        await phone.RenewAsync();

        await phone.AssertRenewalRefusedAsync(replaced);

        await Assert.That(await phone.ReadHouseholdsStatusAsync()).IsEqualTo(HttpStatusCode.OK);
        await phone.RenewAsync();
    }

    [Test]
    public async Task A_replaced_token_used_after_30_seconds_ends_the_sign_in_for_both_holders()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        var replaced = phone.Refresh;
        await phone.RenewAsync();
        await phone.RenewAsync();
        await AgeAsync(person, TimeSpan.FromMinutes(1));

        await phone.AssertRenewalRefusedAsync(replaced);

        await AssertSignedOutAsync(phone, (phone.Access, phone.Refresh));
        await Assert.That(await AppPhone.ListPhonesAsync(person)).IsEmpty();
    }

    [Test]
    public async Task Two_tokens_given_for_one_and_both_used_end_the_sign_in()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        await phone.RenewAsync();
        var first = await phone.RenewWithAsync(phone.Refresh);
        var second = await phone.RenewWithAsync(phone.Refresh);

        var newest = await phone.RenewWithAsync(first.Refresh);
        await phone.AssertRenewalRefusedAsync(second.Refresh);

        await AssertSignedOutAsync(phone, newest);
        await Assert.That(await AppPhone.ListPhonesAsync(person)).IsEmpty();
    }

    [Test]
    [Repeat(5)]
    public async Task Two_tokens_given_for_one_and_used_at_the_same_moment_give_exactly_one_new_pair()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        await phone.RenewAsync();
        var first = await phone.RenewWithAsync(phone.Refresh);
        var second = await phone.RenewWithAsync(phone.Refresh);

        var answers = await Task.WhenAll(
            phone.PostRenewalAsync(first.Refresh),
            phone.PostRenewalAsync(second.Refresh)
        );

        await Assert
            .That(answers.Select(a => a.StatusCode))
            .IsEquivalentTo([HttpStatusCode.OK, HttpStatusCode.BadRequest]);
        var won = await OAuthFlow.ReadTokensAsync(
            answers.Single(a => a.StatusCode == HttpStatusCode.OK)
        );
        await AssertSignedOutAsync(phone, won);
    }

    [Test]
    [Repeat(5)]
    public async Task The_same_renewal_sent_twice_at_the_same_moment_leaves_the_phone_signed_in_with_either_answer()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);

        for (var round = 0; round < 6; round++)
        {
            var answers = await Task.WhenAll(
                phone.PostRenewalAsync(phone.Refresh),
                phone.PostRenewalAsync(phone.Refresh)
            );
            await Assert
                .That(answers.Select(a => a.StatusCode))
                .IsEquivalentTo([HttpStatusCode.OK, HttpStatusCode.OK]);
            phone.Keep(await OAuthFlow.ReadTokensAsync(answers[round % 2]));
        }

        await Assert.That(await phone.ReadHouseholdsStatusAsync()).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_token_whose_answer_was_lost_is_good_for_a_year_from_that_renewal()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        await phone.RenewAsync();

        await AgeAsync(person, TimeSpan.FromDays(300));
        await phone.RenewWithAsync(phone.Refresh);
        await AgeAsync(person, TimeSpan.FromDays(70));

        await phone.RenewAsync();
        await Assert.That(await phone.ReadHouseholdsStatusAsync()).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_late_copy_of_the_request_before_arriving_with_a_renewal_never_ends_the_sign_in()
    {
        using var person = await OAuthPerson.RegisterAsync(System);
        using var phone = await AppPhone.SignInAsync(System, person);
        await phone.RenewAsync();

        for (var round = 0; round < 40; round++)
        {
            var before = phone.Refresh;
            await phone.RenewAsync();
            var renewal = phone.PostRenewalAsync(phone.Refresh);
            var copy = phone.PostRenewalAsync(before);

            phone.Keep(await OAuthFlow.ReadTokensAsync(await renewal));
            await copy;
            await Assert
                .That(await phone.ReadHouseholdsStatusAsync())
                .IsEqualTo(HttpStatusCode.OK)
                .Because($"round {round}");
        }

        await phone.RenewAsync();
    }
}
