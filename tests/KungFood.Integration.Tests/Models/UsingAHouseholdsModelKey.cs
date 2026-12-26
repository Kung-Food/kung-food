using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Models;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Models;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Models;

/// <summary>Which key answers a household's AI job (issue 605). Each test's key is its own, so it picks out only its own calls.</summary>
public class UsingAHouseholdsModelKey
{
    public sealed record Proposal(string Title);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [ClassDataSource<UseCaseSystemWithNoServerModel>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystemWithNoServerModel NoServerModel { get; init; }

    [Test]
    public async Task A_household_with_a_key_of_its_own_is_asked_with_it_and_one_without_is_not()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var key = await SaveKeyAsync(App, sam);
        var input = CreateInput();
        App.Models.Answer(ModelAsk.Mentioning(input), new Proposal("Pancakes"), CreateUsage());

        var mine = await AskAsync(sam, input);
        var theirs = await AskAsync(alex, input);

        await Assert.That(mine.IsSuccess).IsTrue();
        await Assert.That(theirs.IsSuccess).IsTrue();
        var asks = App.Models.GetAsks(ModelAsk.Mentioning(input));
        await Assert
            .That(asks[0].HouseholdKey!.Provider)
            .IsEqualTo(HouseholdModelProvider.Anthropic);
        await Assert.That(asks[0].HouseholdKey!.Secret!.Value).IsEqualTo(key);
        await Assert.That(asks[1].HouseholdKey).IsNull();
        await Assert.That((await App.GetModelUsageAsync(sam)).Calls).IsEqualTo(0);
        await Assert.That((await App.GetModelUsageAsync(alex)).Calls).IsEqualTo(1);
    }

    [Test]
    public async Task A_household_with_a_key_of_its_own_is_answered_with_a_budget_of_zero()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveBudgetAsync(sam, 0m);
        await SaveKeyAsync(App, sam);

        var asked = await AskCostingAsync(sam, 2m);

        await Assert.That(asked.IsSuccess).IsTrue();
        var usage = await App.GetModelUsageAsync(sam);
        await Assert.That(usage.UsesHouseholdKey).IsTrue();
        await Assert.That(usage.BudgetSpent).IsFalse();
        await Assert.That(usage.CapUsd).IsEqualTo(0m);
    }

    [Test]
    public async Task A_household_that_spent_its_budget_is_answered_once_it_saves_a_key()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveBudgetAsync(sam, 1m);
        await AskCostingAsync(sam, 1m);
        var refused = await AskCostingAsync(sam, 1m);
        await SaveKeyAsync(App, sam);

        var asked = await AskCostingAsync(sam, 1m);

        await Assert.That(refused.Errors.Single()).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(asked.IsSuccess).IsTrue();
    }

    [Test]
    public async Task An_answer_from_its_own_key_that_cannot_be_used_is_recorded_and_does_not_count()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveKeyAsync(App, sam);
        var input = CreateInput();
        App.Models.AnswerNonConforming(
            ModelAsk.Mentioning(input),
            "not JSON",
            ModelUsages.CreateUsageCosting(2m)
        );

        var asked = await AskAsync(sam, input);

        await Assert.That(asked.Errors.Single()).IsTypeOf<ModelAnswerNotUsable>();
        var usage = await App.GetModelUsageAsync(sam);
        await Assert.That(usage.SpentUsd).IsEqualTo(0m);
        await Assert.That(usage.Calls).IsEqualTo(0);
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        var recorded = await Databases.QueryScalarAsync<long>(
            admin,
            "SELECT count(*) FROM \"ModelCalls\" WHERE \"HouseholdId\" = @household AND \"WithHouseholdKey\"",
            ("household", sam.HouseholdId)
        );
        await Assert.That(recorded).IsEqualTo(1);
    }

    [Test]
    public async Task A_call_recorded_before_calls_were_marked_counts_towards_the_budget()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveBudgetAsync(sam, 1m);
        await using (var admin = await Databases.Open(App.System, Databases.AdminResource))
            await Databases.Run(
                admin,
                """
                INSERT INTO "ModelCalls"
                    ("HouseholdId", "Id", "Capability", "Model", "InputTokens", "OutputTokens", "CostUsd", "At", "CalledBy")
                VALUES (@household, @id, 'ExtractRecipe', 'a-model', 10, 10, 1, @at, @account)
                """,
                ("household", sam.HouseholdId),
                ("id", Guid.NewGuid()),
                ("at", App.Clock.GetUtcNow()),
                ("account", sam.AccountId)
            );

        var asked = await AskCostingAsync(sam, 1m);

        await Assert.That(asked.Errors.Single()).IsTypeOf<ModelBudgetSpent>();
    }

    [Test]
    public async Task A_call_on_its_own_key_is_recorded_with_its_tokens_and_marked_as_that()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveKeyAsync(App, sam);

        await AskCostingAsync(sam, 2m);

        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await using var command = new Npgsql.NpgsqlCommand(
            """
            SELECT "InputTokens", "CostUsd", "WithHouseholdKey"
            FROM "ModelCalls" WHERE "HouseholdId" = @household
            """,
            admin
        );
        command.Parameters.AddWithValue("household", sam.HouseholdId);
        await using var reader = await command.ExecuteReaderAsync();
        await Assert.That(await reader.ReadAsync()).IsTrue();
        await Assert.That(reader.GetInt64(0)).IsEqualTo(2_000_000);
        await Assert.That(reader.GetDecimal(1)).IsEqualTo(2m);
        await Assert.That(reader.GetBoolean(2)).IsTrue();
        await Assert.That(await reader.ReadAsync()).IsFalse();
    }

    [Test]
    public async Task A_household_that_removed_its_key_is_held_to_what_it_spent_on_the_servers()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveBudgetAsync(sam, 1m);
        await SaveKeyAsync(App, sam);
        await AskCostingAsync(sam, 5m);
        await App.Send<Result>(new RemoveHouseholdModelKey(sam));
        var input = CreateInput();

        var first = await AskCostingAsync(sam, 1m, input);
        var usage = await App.GetModelUsageAsync(sam);
        var overBudget = await AskCostingAsync(sam, 1m);
        await SaveBudgetAsync(sam, 0m);
        var atZero = await AskCostingAsync(sam, 1m);

        await Assert.That(first.IsSuccess).IsTrue();
        await Assert
            .That(App.Models.GetAsks(ModelAsk.Mentioning(input)).Single().HouseholdKey)
            .IsNull();
        await Assert.That(usage.UsesHouseholdKey).IsFalse();
        await Assert.That(usage.SpentUsd).IsEqualTo(1m);
        await Assert.That(usage.Calls).IsEqualTo(1);
        await Assert.That(overBudget.Errors.Single()).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(atZero.Errors.Single()).IsTypeOf<ModelBudgetSpent>();
    }

    [Test]
    public async Task A_key_that_needs_saving_again_is_not_used_and_neither_is_the_servers()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveKeyAsync(App, sam);
        await BreakKeyAsync(sam);
        var input = CreateInput();

        var asked = await AskAsync(sam, input);

        await AssertNotUsable(asked, HouseholdModelKeyFault.NeedsSavingAgain);
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(input))).IsEmpty();
    }

    [Test]
    public async Task A_key_that_needs_saving_again_is_said_so_and_not_as_a_spent_budget()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveBudgetAsync(sam, 0m);
        await SaveKeyAsync(App, sam);
        await BreakKeyAsync(sam);

        var asked = await AskAsync(sam, CreateInput());

        await AssertNotUsable(asked, HouseholdModelKeyFault.NeedsSavingAgain);
        await Assert.That((await App.GetModelUsageAsync(sam)).BudgetSpent).IsFalse();
    }

    [Test]
    public async Task A_key_the_provider_will_not_take_is_said_so_and_the_server_is_not_asked_instead()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveKeyAsync(App, sam);
        var input = CreateInput();
        App.Models.AnswerKeyNotUsable(
            ModelAsk.Mentioning(input),
            HouseholdModelKeyFault.OutOfCredit
        );

        var asked = await AskAsync(sam, input);

        await AssertNotUsable(asked, HouseholdModelKeyFault.OutOfCredit);
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(input)).Count).IsEqualTo(1);
        await Assert.That((await App.GetModelUsageAsync(sam)).Calls).IsEqualTo(0);
    }

    [Test]
    public async Task A_household_with_a_key_has_a_model_on_a_server_with_none()
    {
        var (sam, alex) = await NoServerModel.CreateTwoHouseholdsAsync();
        await SaveKeyAsync(NoServerModel, sam);

        await Assert.That((await NoServerModel.GetModelUsageAsync(sam)).ModelConfigured).IsTrue();
        await Assert.That((await NoServerModel.GetModelUsageAsync(alex)).ModelConfigured).IsFalse();
    }

    [Test]
    public async Task A_scan_that_the_households_key_cannot_read_says_it_was_the_key()
    {
        var sam = await App.CreateHouseholdAsync();
        var key = await SaveKeyAsync(App, sam);
        App.Models.AnswerKeyNotUsable(
            ask => ask.HouseholdKey?.Secret?.Value == key,
            HouseholdModelKeyFault.Refused
        );

        var scan = await ImportScenes.ImportFileAsync(
            App,
            sam,
            DocumentFixtures.CreateScannedPdf(pages: 4),
            "card.pdf"
        );
        var photo = await ImportScenes.ImportFileAsync(
            App,
            sam,
            await ImportScenes.CreateJpegAsync(App, 612, 408),
            "card.jpg"
        );

        await Assert.That(scan.Failure).IsEqualTo(ImportFailure.ModelKeyNotUsable);
        await Assert.That(photo.Failure).IsEqualTo(ImportFailure.ModelKeyNotUsable);
    }

    private static async Task<string> SaveKeyAsync(UseCaseSystem app, Caller who)
    {
        var key = $"test-{Guid.NewGuid():N}";
        await app.Send<Result<SavedHouseholdModelKey>>(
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

    private Task SaveBudgetAsync(Caller caller, decimal usd) =>
        App.Send<Result>(new SetHouseholdModelBudget(caller.AccountId, caller.HouseholdId, usd));

    private Task<Result<ModelAnswer<Proposal>>> AskCostingAsync(Caller caller, decimal usd) =>
        AskCostingAsync(caller, usd, CreateInput());

    private Task<Result<ModelAnswer<Proposal>>> AskCostingAsync(
        Caller caller,
        decimal usd,
        string input
    )
    {
        App.Models.Answer(
            ModelAsk.Mentioning(input),
            new Proposal("Pancakes"),
            ModelUsages.CreateUsageCosting(usd)
        );
        return AskAsync(caller, input);
    }

    private static string CreateInput() => $"Mix flour {Guid.NewGuid():N}";

    private static ModelUsage CreateUsage() => new("a-model", 10, 10, new ModelPrice(1m, 1m));

    private Task<Result<ModelAnswer<Proposal>>> AskAsync(Caller caller, string input) =>
        App.UsePortAsync<ModelCaller, Result<ModelAnswer<Proposal>>>(models =>
            models.AskAsync<Proposal>(
                caller,
                ModelCapability.ExtractRecipe,
                "Read the recipe.",
                input
            )
        );

    private static async Task AssertNotUsable(
        Result<ModelAnswer<Proposal>> asked,
        HouseholdModelKeyFault fault
    )
    {
        await Assert.That(asked.IsFailed).IsTrue();
        var error = asked.Errors.Single();
        await Assert.That(error).IsTypeOf<HouseholdModelKeyNotUsable>();
        await Assert.That(((HouseholdModelKeyNotUsable)error).Fault).IsEqualTo(fault);
    }
}
