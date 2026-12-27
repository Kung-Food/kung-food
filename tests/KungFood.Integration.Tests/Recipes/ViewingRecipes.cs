using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Recipes;
using KungFood.Domain.Accounts;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Recipes;

/// <summary>A person's last view of each recipe (issue 622).</summary>
public class ViewingRecipes
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<Recipe> CreateRecipeAsync(Caller who, string title) =>
        (await App.Send<Result<Recipe>>(new CreateRecipe(who, title, [], []))).Value;

    private Task<Result<DateTimeOffset>> ViewAsync(Caller who, Recipe recipe, DateTimeOffset at)
    {
        App.Clock.Set(at);
        return App.Send<Result<DateTimeOffset>>(new RecordRecipeView(who, recipe.Id));
    }

    private async Task<Dictionary<string, DateTimeOffset?>> ReadViewTimesAsync(Caller who) =>
        (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who))
        ).Value.ToDictionary(r => r.Title, r => r.LastViewedAt);

    private async Task<long> CountViewRowsAsync(string column, Guid id)
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        return await Databases.QueryScalarAsync<long>(
            admin,
            $"SELECT count(*) FROM \"RecipeViews\" WHERE \"{column}\" = @id",
            ("id", id)
        );
    }

    private async Task<(
        Caller Sam,
        RegisteredAccount Alex,
        Caller AlexAtSams
    )> ShareHouseholdAsync()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        return (sam.Caller, alex, await alex.JoinAsync(App, sam));
    }

    [Test]
    public async Task Each_person_of_a_household_sees_only_their_own_view_times()
    {
        var (sam, _, alex) = await ShareHouseholdAsync();
        var soup = await CreateRecipeAsync(sam, "Soup");
        var stew = await CreateRecipeAsync(sam, "Stew");

        var recorded = await ViewAsync(sam, soup, Noon);
        await ViewAsync(alex, stew, Noon.AddHours(1));

        await Assert.That(recorded.Value).IsEqualTo(Noon);
        var sams = await ReadViewTimesAsync(sam);
        await Assert.That(sams["Soup"]).IsEqualTo(Noon);
        await Assert.That(sams["Stew"]).IsNull();
        var alexs = await ReadViewTimesAsync(alex);
        await Assert.That(alexs["Soup"]).IsNull();
        await Assert.That(alexs["Stew"]).IsEqualTo(Noon.AddHours(1));
    }

    [Test]
    public async Task Viewing_again_keeps_one_time_the_newer_and_an_older_one_never_replaces_it()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await CreateRecipeAsync(sam, "Soup");
        await ViewAsync(sam, soup, Noon);

        await ViewAsync(sam, soup, Noon.AddHours(2));
        var late = await App.UsePortAsync<IRecipeViewRepository, DateTimeOffset?>(views =>
            views.RecordAsync(sam.HouseholdId, sam.AccountId, soup.Id, Noon.AddHours(1))
        );

        await Assert.That(late).IsEqualTo(Noon.AddHours(2));
        await Assert.That((await ReadViewTimesAsync(sam))["Soup"]).IsEqualTo(Noon.AddHours(2));
        await Assert.That(await CountViewRowsAsync("RecipeId", soup.Id)).IsEqualTo(1);
    }

    [Test]
    public async Task A_recipe_of_another_household_is_refused_as_absent_and_nothing_is_saved()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var soup = await CreateRecipeAsync(sam, "Soup");

        var refused = await ViewAsync(alex, soup, Noon);

        await Assert.That(refused.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(await CountViewRowsAsync("RecipeId", soup.Id)).IsEqualTo(0);
    }

    [Test]
    public async Task Deleting_a_recipe_removes_its_views()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await CreateRecipeAsync(sam, "Soup");
        await ViewAsync(sam, soup, Noon);
        await Assert.That(await CountViewRowsAsync("RecipeId", soup.Id)).IsEqualTo(1);

        await App.Send<Result>(new DeleteRecipe(sam, soup.Id));

        await Assert.That(await CountViewRowsAsync("RecipeId", soup.Id)).IsEqualTo(0);
    }

    [Test]
    public async Task Deleting_an_account_removes_the_views_of_that_person_only()
    {
        var (sam, alex, alexAtSams) = await ShareHouseholdAsync();
        var soup = await CreateRecipeAsync(sam, "Soup");
        await ViewAsync(sam, soup, Noon);
        await ViewAsync(alexAtSams, soup, Noon);
        var email = (await App.Send<Result<Account>>(new GetAccount(alex.AccountId))).Value.Email;

        var deleted = await App.Send<Result>(
            new DeleteAccount(alex.AccountId, alex.AccountId, email, Noon.AddMinutes(-1))
        );

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(await CountViewRowsAsync("AccountId", alex.AccountId)).IsEqualTo(0);
        await Assert.That(await CountViewRowsAsync("RecipeId", soup.Id)).IsEqualTo(1);
    }

    [Test]
    public async Task A_cookbooks_list_has_no_view_time()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await CreateRecipeAsync(sam, "Soup");
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        await App.Add(sam, cookbook, soup);
        await ViewAsync(sam, soup, Noon);

        var contents = await App.OpenCookbookAsync(sam, cookbook);

        await Assert.That(contents.Recipes.Single().LastViewedAt).IsNull();
    }
}
