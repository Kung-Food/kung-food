using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Models;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Models;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Models;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Admin;

/// <summary>A call on a household's own key is in no figure of the server: the ceiling, the households list and the Overview.</summary>
[NotInParallel]
public class LeavingOwnKeyCallsOutOfTheServersSpend
{
    public sealed record Proposal(string Title);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Before(Test)]
    [After(Test)]
    public async Task ForgetTheSavedSettingsAsync()
    {
        await App.ClearSavedModelCeilingAsync();
        await App.ClearSavedModelBudgetAsync();
        await App.ClearSavedStorageQuotaAsync();
    }

    [Test]
    public async Task A_reached_ceiling_holds_a_household_without_a_key_and_not_one_with_its_own()
    {
        App.Clock.Set(new DateTimeOffset(2039, 3, 10, 12, 0, 0, TimeSpan.Zero));
        var admin = await RegisterAdminAsync();
        var own = await App.CreateHouseholdAsync();
        var other = await App.CreateHouseholdAsync();
        await SaveCeilingAsync(admin, 0.5m);
        await AskAsync(other, 0.5m);
        await SaveKeyAsync(own);

        var answered = await AskAsync(own, 2m);
        var refused = await AskAsync(other, 0.1m);

        await Assert.That(answered.IsSuccess).IsTrue();
        await Assert.That(refused.Errors.Single()).IsTypeOf<ModelCeilingReached>();
        await Assert.That((await GetModelUsageAsync(own)).ServerPaused).IsFalse();
        await Assert.That((await GetModelUsageAsync(other)).ServerPaused).IsTrue();
    }

    [Test]
    public async Task Calls_on_its_own_key_that_cost_more_than_both_limits_show_in_no_figure()
    {
        App.Clock.Set(new DateTimeOffset(2039, 4, 10, 12, 0, 0, TimeSpan.Zero));
        var admin = await RegisterAdminAsync();
        var marker = Guid.NewGuid().ToString("N");
        // "!" sorts ahead of the households other tests leave, inside the ten the Overview answers.
        var own = await RegisteredAccount.RegisterAsync(App, $"!A {marker}");
        var other = await RegisteredAccount.RegisterAsync(App, $"!B {marker}");
        await SaveCeilingAsync(admin, 5m);
        await SaveKeyAsync(own.Caller);
        await AskAsync(own.Caller, 50m);
        await AskAsync(other.Caller, 0.5m);

        var usage = await GetModelUsageAsync(own.Caller);
        var others = await GetModelUsageAsync(other.Caller);
        var listed = (
            await App.Send<Result<AdminHouseholdPage>>(
                new ListAdminHouseholds(marker, AdminHouseholdSort.Spend, 1)
            )
        )
            .Value
            .Households;
        var one = (
            await App.Send<Result<AdminHousehold>>(new GetAdminHousehold(own.Caller.HouseholdId))
        ).Value;
        var overview = (await App.Send<Result<AdminOverviewSummary>>(new GetAdminOverview())).Value;

        await Assert.That(usage.SpentUsd).IsEqualTo(0m);
        await Assert.That(usage.Calls).IsEqualTo(0);
        await Assert.That(others.ServerPaused).IsFalse();
        await Assert
            .That(listed.Select(h => h.Id))
            .IsEquivalentTo(
                [other.Caller.HouseholdId, own.Caller.HouseholdId],
                CollectionOrdering.Matching
            );
        await Assert.That(listed[1].SpentUsd).IsEqualTo(0m);
        await Assert.That(one.SpentUsd).IsEqualTo(0m);
        await Assert.That(overview.SpendUsd).IsEqualTo(0.5m);
        await Assert
            .That(overview.HouseholdsToCheck.Households.Select(h => h.Id))
            .DoesNotContain(own.Caller.HouseholdId);
    }

    private async Task<Guid> RegisterAdminAsync() =>
        await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");

    private Task SaveCeilingAsync(Guid admin, decimal ceiling) =>
        App.Send<Result>(new SetServerSettings(admin, 1m, null, ceiling));

    private Task SaveKeyAsync(Caller caller) =>
        App.Send<Result<SavedHouseholdModelKey>>(
            new SaveHouseholdModelKey(
                caller,
                HouseholdModelProvider.Anthropic,
                new ModelKeySecret($"test-{Guid.NewGuid():N}"),
                null,
                null,
                null
            )
        );

    private async Task<Result<ModelAnswer<Proposal>>> AskAsync(Caller caller, decimal usd)
    {
        var input = $"Mix flour {Guid.NewGuid():N}";
        App.Models.Answer(
            ModelAsk.Mentioning(input),
            new Proposal("Pancakes"),
            ModelUsages.CreateUsageCosting(usd)
        );
        return await App.UsePortAsync<ModelCaller, Result<ModelAnswer<Proposal>>>(models =>
            models.AskAsync<Proposal>(
                caller,
                ModelCapability.ExtractRecipe,
                "Read the recipe.",
                input
            )
        );
    }

    private Task<ModelUsageSummary> GetModelUsageAsync(Caller caller) =>
        App.Send<ModelUsageSummary>(new GetModelUsage(caller));
}
