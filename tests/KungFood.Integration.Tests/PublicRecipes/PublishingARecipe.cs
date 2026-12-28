using FluentResults;
using KungFood.Application.PublicCookbooks;
using KungFood.Application.PublicRecipes;
using KungFood.Application.Recipes;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.PublicCookbooks;
using KungFood.Domain.PublicRecipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.CookbookSharing;
using KungFood.Integration.Tests.PublicCookbooks;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.PublicRecipes;

/// <summary>Publishing one recipe by public link; scenario numbers are issue 650.</summary>
public class PublishingARecipe
{
    private const string Origin = "https://kung.example";

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<PublicRecipePage>> ReadLinkedRecipeAsync(string token) =>
        App.Send<Result<PublicRecipePage>>(new ReadLinkedRecipe(token, Origin));

    [Test]
    public async Task Two_A_recipe_has_no_public_page_until_a_member_turns_it_on_and_the_same_link_is_shown_again()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var recipe = await App.MakeRecipe(a, "Pie");

        var before = await App.Send<Result<PublicRecipeLink?>>(
            new GetPublicRecipeLink(a, recipe.Id)
        );
        var on = await App.Send<Result<PublicRecipeLink>>(new TurnOnPublicRecipeLink(a, recipe.Id));
        var again = await App.Send<Result<PublicRecipeLink>>(
            new TurnOnPublicRecipeLink(a, recipe.Id)
        );
        var shown = await App.Send<Result<PublicRecipeLink?>>(
            new GetPublicRecipeLink(a, recipe.Id)
        );

        await Assert.That(before.Value).IsNull();
        await Assert.That(PublicRecipeRules.IsToken(on.Value.Token)).IsTrue();
        await Assert.That(on.Value.RecipeId).IsEqualTo(recipe.Id);
        await Assert.That(again.Value).IsEqualTo(on.Value);
        await Assert.That(shown.Value).IsEqualTo(on.Value);
    }

    [Test]
    public async Task Two_members_turning_it_on_at_once_get_the_same_link()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var recipe = await App.MakeRecipe(a, "Pie");

        var all = await Task.WhenAll(
            Enumerable
                .Range(0, 6)
                .Select(_ =>
                    App.Send<Result<PublicRecipeLink>>(new TurnOnPublicRecipeLink(a, recipe.Id))
                )
        );

        await Assert.That(all.Select(r => r.Value.Token).Distinct().Count()).IsEqualTo(1);
    }

    [Test]
    public async Task Three_Turning_it_off_ends_the_page_at_once_and_turning_it_on_again_makes_a_different_link()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var (recipe, link) = await App.PublishRecipeAsync(a, "Pie");

        var off = await App.Send<Result>(new TurnOffPublicRecipeLink(a, recipe.Id));
        var offAgain = await App.Send<Result>(new TurnOffPublicRecipeLink(a, recipe.Id));
        var gone = await ReadLinkedRecipeAsync(link.Token);
        var second = await App.Send<Result<PublicRecipeLink>>(
            new TurnOnPublicRecipeLink(a, recipe.Id)
        );
        var stillGone = await ReadLinkedRecipeAsync(link.Token);

        await Assert.That(off.IsSuccess).IsTrue();
        await Assert.That(offAgain.IsSuccess).IsTrue();
        await Assert.That(gone.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert.That(second.Value.Token).IsNotEqualTo(link.Token);
        await Assert.That(stillGone.HasError<NoSuchPublicPage>()).IsTrue();
    }

    [Test]
    public async Task Four_Deleting_the_recipe_ends_the_page()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var (recipe, link) = await App.PublishRecipeAsync(a, "Pie");

        await App.Send<Result>(new DeleteRecipe(a, recipe.Id));

        await Assert
            .That((await ReadLinkedRecipeAsync(link.Token)).HasError<NoSuchPublicPage>())
            .IsTrue();
    }

    [Test]
    public async Task Seven_A_recipe_link_opens_no_cookbook_and_a_cookbook_link_opens_no_recipe_page()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var (recipe, link) = await App.PublishRecipeAsync(a, "Pie");
        var other = await App.MakeRecipe(a, "Secret stew");
        var (_, cookbookLink) = await App.PublishCookbookAsync(a, "Weeknights", "Soup");

        var asCookbook = await App.Send<Result<PublicCookbookPage>>(
            new ReadPublicCookbook(link.Token)
        );
        var anotherRecipe = await App.Send<Result<PublicRecipePage>>(
            new ReadPublicRecipe(link.Token, other.Id, Origin)
        );
        var asRecipe = await ReadLinkedRecipeAsync(cookbookLink.Token);
        var own = await ReadLinkedRecipeAsync(link.Token);

        await Assert.That(asCookbook.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert.That(anotherRecipe.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert.That(asRecipe.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert.That(own.Value.Recipe.Id).IsEqualTo(recipe.Id);
    }

    [Test]
    public async Task Eight_The_recipes_link_and_the_link_of_a_cookbook_that_holds_it_are_turned_off_apart()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var (first, firstCookbook) = await App.PublishRecipeInPublicCookbookAsync(a, "Pie");
        var (second, secondCookbook) = await App.PublishRecipeInPublicCookbookAsync(a, "Soup");

        await App.Send<Result>(new TurnOffPublicRecipeLink(a, first.Recipe.Id));
        await App.Send<Result>(new TurnOffPublicCookbookLink(a, secondCookbook.CookbookId));

        var keptCookbook = await App.Send<Result<PublicRecipePage>>(
            new ReadPublicRecipe(firstCookbook.Token, first.Recipe.Id, Origin)
        );
        var keptRecipe = await ReadLinkedRecipeAsync(second.Link.Token);

        await Assert.That(keptCookbook.IsSuccess).IsTrue();
        await Assert.That(keptRecipe.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Nine_Another_household_cannot_turn_on_see_or_turn_off_the_page_even_of_a_recipe_shared_with_it()
    {
        var (a, c) = await App.CreateTwoHouseholdsAsync();
        var (b, _) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var (recipe, link) = await App.PublishRecipeAsync(a, "Pie");
        await App.Add(a, cookbook, recipe);
        await App.AcceptAsync(b, await App.LinkAsync(a, cookbook, CookbookShareRole.Editor));

        foreach (var other in new[] { b, c })
        {
            var shown = await App.Send<Result<PublicRecipeLink?>>(
                new GetPublicRecipeLink(other, recipe.Id)
            );
            var on = await App.Send<Result<PublicRecipeLink>>(
                new TurnOnPublicRecipeLink(other, recipe.Id)
            );
            var off = await App.Send<Result>(new TurnOffPublicRecipeLink(other, recipe.Id));

            await Assert.That(shown.HasError<NoSuchRecipe>()).IsTrue();
            await Assert.That(on.HasError<NoSuchRecipe>()).IsTrue();
            await Assert.That(off.HasError<NoSuchRecipe>()).IsTrue();
        }

        await Assert.That((await ReadLinkedRecipeAsync(link.Token)).IsSuccess).IsTrue();
    }
}
