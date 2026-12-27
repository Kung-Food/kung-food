using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Invitations;
using KungFood.Application.Models;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Models;

namespace KungFood.Integration.Tests.Models;

/// <summary>Testing a household's saved key (issue 619). Each test's key is its own, so it picks out only its own calls.</summary>
public class TestingAHouseholdsModelKey
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_key_that_gets_an_answer_in_the_form_works_and_the_call_is_recorded_on_it(
        bool ready
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var key = await SaveKeyAsync(sam);
        App.Models.Answer(
            PickCallsWith(key),
            new ModelKeyTestAnswer(ready),
            ModelUsages.CreateUsageCosting(2m)
        );

        var tested = await TestKeyAsync(sam);

        await Assert.That(tested.IsSuccess).IsTrue();
        var ask = App.Models.GetAsks(PickCallsWith(key)).Single();
        await Assert.That(ask.Capability).IsEqualTo(ModelCapability.TestHouseholdKey);
        await Assert.That(await CountRecordedTestsAsync(sam)).IsEqualTo(1);
        var usage = await App.GetModelUsageAsync(sam);
        await Assert.That(usage.Calls).IsEqualTo(0);
        await Assert.That(usage.SpentUsd).IsEqualTo(0m);
    }

    [Test]
    [Arguments(HouseholdModelKeyFault.Refused)]
    [Arguments(HouseholdModelKeyFault.OutOfCredit)]
    [Arguments(HouseholdModelKeyFault.NotFound)]
    [Arguments(HouseholdModelKeyFault.AddressNotPublic)]
    public async Task A_key_the_provider_will_not_take_says_why_and_the_server_is_not_asked(
        HouseholdModelKeyFault fault
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var key = await SaveKeyAsync(sam);
        App.Models.AnswerKeyNotUsable(PickCallsWith(key), fault);

        var tested = await TestKeyAsync(sam);

        var error = (HouseholdModelKeyNotUsable)tested.Errors.Single();
        await Assert.That(error.Fault).IsEqualTo(fault);
        await AssertServerNeverTestedAsync();
    }

    [Test]
    public async Task A_provider_that_does_not_answer_is_said_to_be_unavailable()
    {
        var sam = await App.CreateHouseholdAsync();
        var key = await SaveKeyAsync(sam);
        App.Models.AnswerUnavailable(PickCallsWith(key), "no answer");

        var tested = await TestKeyAsync(sam);

        await Assert.That(tested.Errors.Single()).IsTypeOf<ModelUnavailable>();
        await AssertServerNeverTestedAsync();
    }

    [Test]
    public async Task An_answer_that_is_not_in_the_form_asked_for_is_said_so_and_recorded()
    {
        var sam = await App.CreateHouseholdAsync();
        var key = await SaveKeyAsync(sam);
        App.Models.AnswerNonConforming(PickCallsWith(key), "not JSON", ModelUsages.CreateUsage());

        var tested = await TestKeyAsync(sam);

        await Assert.That(tested.Errors.Single()).IsTypeOf<ModelAnswerNotUsable>();
        await Assert.That(await CountRecordedTestsAsync(sam)).IsEqualTo(1);
        await AssertServerNeverTestedAsync();
    }

    [Test]
    public async Task With_no_key_saved_it_is_refused_and_no_model_is_asked()
    {
        var sam = await App.CreateHouseholdAsync();

        var tested = await TestKeyAsync(sam);

        await Assert.That(tested.Errors.Single()).IsTypeOf<NoHouseholdModelKey>();
        await Assert.That(await CountRecordedTestsAsync(sam)).IsEqualTo(0);
        await AssertServerNeverTestedAsync();
    }

    [Test]
    public async Task A_member_who_is_not_an_owner_and_someone_outside_are_refused()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var outsider = await RegisteredAccount.RegisterAsync(App, "Kim");
        var asMember = await alex.JoinAsync(App, sam);
        var key = await SaveKeyAsync(sam.Caller);

        var byMember = await TestKeyAsync(asMember);
        var byOutsider = await TestKeyAsync(
            new Caller(outsider.Caller.AccountId, sam.Caller.HouseholdId)
        );

        await Assert.That(byMember.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(byOutsider.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(App.Models.GetAsks(PickCallsWith(key))).IsEmpty();
    }

    [Test]
    public async Task A_key_that_needs_saving_again_is_said_so_and_no_model_is_asked()
    {
        var sam = await App.CreateHouseholdAsync();
        var key = await SaveKeyAsync(sam);
        await BreakKeyAsync(sam);

        var tested = await TestKeyAsync(sam);

        var error = (HouseholdModelKeyNotUsable)tested.Errors.Single();
        await Assert.That(error.Fault).IsEqualTo(HouseholdModelKeyFault.NeedsSavingAgain);
        await Assert.That(App.Models.GetAsks(PickCallsWith(key))).IsEmpty();
        await AssertServerNeverTestedAsync();
    }

    [Test]
    public async Task A_household_with_a_budget_of_zero_can_test_its_key()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.Send<Result>(new SetHouseholdModelBudget(sam.AccountId, sam.HouseholdId, 0m));
        var key = await SaveKeyAsync(sam);
        App.Models.Answer(
            PickCallsWith(key),
            new ModelKeyTestAnswer(true),
            ModelUsages.CreateUsage()
        );

        var tested = await TestKeyAsync(sam);

        await Assert.That(tested.IsSuccess).IsTrue();
    }

    [Test]
    public async Task The_usage_says_when_the_households_key_needs_saving_again()
    {
        var sam = await App.CreateHouseholdAsync();

        var withNone = await App.GetModelUsageAsync(sam);
        await SaveKeyAsync(sam);
        var withOne = await App.GetModelUsageAsync(sam);
        await BreakKeyAsync(sam);
        var broken = await App.GetModelUsageAsync(sam);

        await Assert.That(withNone.HouseholdKeyNeedsSaving).IsFalse();
        await Assert.That(withOne.HouseholdKeyNeedsSaving).IsFalse();
        await Assert.That(broken.HouseholdKeyNeedsSaving).IsTrue();
        await Assert.That(broken.UsesHouseholdKey).IsTrue();
    }

    private static Func<ModelAsk, bool> PickCallsWith(string key) =>
        ask => ask.HouseholdKey?.Secret?.Value == key;

    /// <summary>No test of a key, in the whole run, may reach the server's model.</summary>
    private async Task AssertServerNeverTestedAsync() =>
        await Assert
            .That(
                App.Models.GetAsks(ask =>
                    ask.Capability == ModelCapability.TestHouseholdKey && ask.HouseholdKey is null
                )
            )
            .IsEmpty();

    private Task<Result> TestKeyAsync(Caller caller) =>
        App.Send<Result>(new TestHouseholdModelKey(caller));

    private async Task<string> SaveKeyAsync(Caller who)
    {
        var key = $"test-{Guid.NewGuid():N}";
        await App.Send<Result<SavedHouseholdModelKey>>(
            new SaveHouseholdModelKey(
                who,
                HouseholdModelProvider.Anthropic,
                new ModelKeySecret(key),
                null,
                null,
                null
            )
        );
        return key;
    }

    private async Task BreakKeyAsync(Caller caller)
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            "UPDATE \"HouseholdModelKeys\" SET \"Provider\" = 'Elsewhere' WHERE \"HouseholdId\" = @household",
            ("household", caller.HouseholdId)
        );
    }

    private async Task<long> CountRecordedTestsAsync(Caller caller)
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        return await Databases.QueryScalarAsync<long>(
            admin,
            "SELECT count(*) FROM \"ModelCalls\" WHERE \"HouseholdId\" = @household AND \"Capability\" = 'TestHouseholdKey' AND \"WithHouseholdKey\"",
            ("household", caller.HouseholdId)
        );
    }
}
