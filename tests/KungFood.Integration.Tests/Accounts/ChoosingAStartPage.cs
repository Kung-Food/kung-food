using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Domain.Accounts;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Accounts;

/// <summary>Choosing the page the app opens on, through the bus.</summary>
public class ChoosingAStartPage
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_new_account_starts_on_Tonight()
    {
        var id = await App.RegisterAccountAsync(CreateEmail());

        var account = await App.Send<Result<Account>>(new GetAccount(id));

        await Assert.That(account.Value.StartPage).IsEqualTo(StartPage.Tonight);
    }

    [Test]
    public async Task A_chosen_page_is_kept_for_that_account_only()
    {
        var sam = await App.RegisterAccountAsync(CreateEmail());
        var alex = await App.RegisterAccountAsync(CreateEmail("alex"), "Alex");

        var chosen = await App.Send<Result>(new SetStartPage(sam, StartPage.Shopping));

        var samNow = await App.Send<Result<Account>>(new GetAccount(sam));
        var alexNow = await App.Send<Result<Account>>(new GetAccount(alex));
        await Assert.That(chosen.IsSuccess).IsTrue();
        await Assert.That(samNow.Value.StartPage).IsEqualTo(StartPage.Shopping);
        await Assert.That(alexNow.Value.StartPage).IsEqualTo(StartPage.Tonight);
    }

    [Test]
    public async Task Tonight_can_be_chosen_again_after_another_page()
    {
        var sam = await App.RegisterAccountAsync(CreateEmail());
        await App.Send<Result>(new SetStartPage(sam, StartPage.Shopping));

        await App.Send<Result>(new SetStartPage(sam, StartPage.Tonight));

        var account = await App.Send<Result<Account>>(new GetAccount(sam));
        await Assert.That(account.Value.StartPage).IsEqualTo(StartPage.Tonight);
    }

    [Test]
    public async Task Choosing_for_an_account_that_does_not_exist_is_refused()
    {
        var chosen = await App.Send<Result>(new SetStartPage(Guid.NewGuid(), StartPage.Recipes));

        await Assert.That(chosen.HasError<NoSuchAccount>()).IsTrue();
    }
}
