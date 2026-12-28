using FluentResults;
using KungFood.Application.PublicCookbooks;
using KungFood.Application.PublicRecipes;
using KungFood.Domain.Households;
using KungFood.Domain.PublicCookbooks;
using KungFood.Domain.PublicRecipes;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.PublicRecipes;

internal static class PublicRecipeScenes
{
    /// <summary>Makes a recipe and turns its public page on.</summary>
    public static async Task<(Recipe Recipe, PublicRecipeLink Link)> PublishRecipeAsync(
        this UseCaseSystem app,
        Caller owner,
        string title
    )
    {
        var recipe = await app.MakeRecipe(owner, title);
        var link = await app.Send<Result<PublicRecipeLink>>(
            new TurnOnPublicRecipeLink(owner, recipe.Id)
        );
        return (recipe, link.Value);
    }

    /// <summary>Makes a recipe with its own public page, in a cookbook with one too.</summary>
    public static async Task<(
        (Recipe Recipe, PublicRecipeLink Link) Published,
        PublicCookbookLink Cookbook
    )> PublishRecipeInPublicCookbookAsync(this UseCaseSystem app, Caller owner, string title)
    {
        var published = await app.PublishRecipeAsync(owner, title);
        var cookbook = await app.MakeCookbook(owner, $"With {title}");
        await app.Add(owner, cookbook, published.Recipe);
        var link = await app.Send<Result<PublicCookbookLink>>(
            new TurnOnPublicCookbookLink(owner, cookbook.Id)
        );
        return (published, link.Value);
    }
}
