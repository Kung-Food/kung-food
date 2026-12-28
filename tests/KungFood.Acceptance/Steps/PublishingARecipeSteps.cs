using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class PublishingARecipeSteps(
    AppScreens screens,
    SignedOutReader reader,
    PublicLink link
)
{
    [When("I turn on the public page of this recipe")]
    public async Task WhenITurnOnThePublicPage() =>
        link.Address = await screens.RecipeSharing.TurnOnThePublicPageAsync();

    [Then("they see the recipe {string} and no cookbook")]
    public Task ThenTheySeeTheRecipeAlone(string title) =>
        reader.Page.ShouldShowTheRecipeAloneAsync(title);
}
