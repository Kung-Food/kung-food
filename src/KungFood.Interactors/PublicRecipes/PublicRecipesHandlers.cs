using FluentResults;
using KungFood.Application.PublicCookbooks;
using KungFood.Application.PublicRecipes;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.PublicRecipes;
using KungFood.Interactors.PublicPages;
using KungFood.Interactors.RecipePhotos;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.PublicRecipes;

[WolverineHandler]
public static class PublicRecipesHandlers
{
    public static async Task<Result<PublicRecipeLink?>> Handle(
        GetPublicRecipeLink query,
        IRecipeRepository recipes,
        IPublicRecipeLinkRepository links,
        CancellationToken cancellationToken
    ) =>
        await recipes.ExistsAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            ? Result.Ok(
                await links.FindAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            )
            : Result.Fail<PublicRecipeLink?>(new NoSuchRecipe());

    public static async Task<Result<PublicRecipeLink>> Handle(
        TurnOnPublicRecipeLink command,
        IRecipeRepository recipes,
        IPublicRecipeLinkRepository links,
        TimeProvider clock,
        CancellationToken cancellationToken
    ) =>
        await recipes.ExistsAsync(command.Caller.HouseholdId, command.RecipeId, cancellationToken)
            ? Result.Ok(
                await links.TurnOnAsync(
                    command.Caller.HouseholdId,
                    command.RecipeId,
                    command.Caller.AccountId,
                    PublicRecipeRules.GenerateToken(),
                    clock.GetUtcNow(),
                    cancellationToken
                )
            )
            : Result.Fail<PublicRecipeLink>(new NoSuchRecipe());

    public static async Task<Result> Handle(
        TurnOffPublicRecipeLink command,
        IRecipeRepository recipes,
        IPublicRecipeLinkRepository links,
        CancellationToken cancellationToken
    )
    {
        if (
            !await recipes.ExistsAsync(
                command.Caller.HouseholdId,
                command.RecipeId,
                cancellationToken
            )
        )
            return Result.Fail(new NoSuchRecipe());

        await links.TurnOffAsync(command.Caller.HouseholdId, command.RecipeId, cancellationToken);
        return Result.Ok();
    }

    public static async Task<Result<PublicRecipePage>> Handle(
        ReadLinkedRecipe query,
        IPublicRecipeLinkRepository links,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        if (
            await FindAccessAsync(query.Token, links, cancellationToken) is not { } access
            || await recipes.FindAsync(access.HouseholdId, access.RecipeId, cancellationToken)
                is not { } found
        )
            return Result.Fail<PublicRecipePage>(new NoSuchPublicPage());

        return Result.Ok(
            await PublicRecipePages.BuildPageAsync(
                access.HouseholdId,
                found,
                cookbookName: null,
                PublicRecipeRules.BuildRecipePath(query.Token!),
                query.Origin,
                photos,
                cancellationToken
            )
        );
    }

    public static async Task<Result<Blob>> Handle(
        ReadLinkedRecipePhotoImage query,
        IPublicRecipeLinkRepository links,
        IRecipePhotoRepository photos,
        HouseholdFiles blobs,
        CancellationToken cancellationToken
    )
    {
        if (await FindAccessAsync(query.Token, links, cancellationToken) is not { } access)
            return Result.Fail<Blob>(new NoSuchPublicPage());

        var read = await RecipePhotoImages.ReadAsync(
            access.HouseholdId,
            access.RecipeId,
            query.Variant,
            photos,
            blobs,
            cancellationToken
        );
        return read.IsSuccess ? read : Result.Fail<Blob>(new NoSuchPublicPage());
    }

    /// <summary>Finds what a public token opens, refusing a text not shaped like a token before any read.</summary>
    private static async Task<PublicRecipeAccess?> FindAccessAsync(
        string? token,
        IPublicRecipeLinkRepository links,
        CancellationToken cancellationToken
    ) =>
        PublicRecipeRules.IsToken(token)
            ? await links.FindByTokenAsync(token!, cancellationToken)
            : null;
}
