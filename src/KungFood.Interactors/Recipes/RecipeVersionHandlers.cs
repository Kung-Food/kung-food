using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Recipes;

/// <summary>Lists, compares and restores the versions of a recipe.</summary>
[WolverineHandler]
public static class RecipeVersionHandlers
{
    public static async Task<Result<IReadOnlyList<RecipeVersionListing>>> Handle(
        ListRecipeVersions query,
        IRecipeRepository recipes,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (await recipes.FindAsync(householdId, query.RecipeId, cancellationToken) is null)
            return Result.Fail<IReadOnlyList<RecipeVersionListing>>(new NoSuchRecipe());

        var saves = await recipes.ListSavesAsync(householdId, query.RecipeId, cancellationToken);
        var names = new Dictionary<Guid, string?>();
        foreach (var account in saves.Select(s => s.SavedBy).Distinct())
            names[account] = (await accounts.FindAsync(account, cancellationToken))?.DisplayName;

        return Result.Ok<IReadOnlyList<RecipeVersionListing>>([
            .. saves.Select(s => new RecipeVersionListing(
                s.Version,
                s.SavedBy,
                names[s.SavedBy],
                s.SavedAt
            )),
        ]);
    }

    public static async Task<Result<IReadOnlyList<RecipeChange>>> Handle(
        CompareRecipeVersions query,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (await recipes.FindAsync(householdId, query.RecipeId, cancellationToken) is null)
            return Result.Fail<IReadOnlyList<RecipeChange>>(new NoSuchRecipe());

        var from = await recipes.FindVersionAsync(
            householdId,
            query.RecipeId,
            query.From,
            cancellationToken
        );
        var to = await recipes.FindVersionAsync(
            householdId,
            query.RecipeId,
            query.To,
            cancellationToken
        );
        return from is null || to is null
            ? Result.Fail<IReadOnlyList<RecipeChange>>(new NoSuchRecipeVersion())
            : Result.Ok(RecipeDiff.Compare(from, to));
    }

    public static async Task<Result<Recipe>> Handle(
        RestoreRecipeVersion command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await recipes.FindAsync(householdId, command.RecipeId, cancellationToken)
            is not { } current
        )
            return Result.Fail<Recipe>(new NoSuchRecipe());
        if (command.ExpectedVersion is null)
            return Result.Fail<Recipe>(new RecipeInvalid("version", "is missing"));
        if (command.ExpectedVersion != current.Version)
            return Result.Fail<Recipe>(new RecipeVersionConflict());
        if (
            await recipes.FindVersionAsync(
                householdId,
                command.RecipeId,
                command.Version,
                cancellationToken
            )
            is not { } saved
        )
            return Result.Fail<Recipe>(new NoSuchRecipeVersion());

        var restored = (
            await SubRecipeLinkChecker.DropBrokenLinksAsync(
                householdId,
                saved,
                recipes,
                cancellationToken
            )
        ) with
        {
            CreatedAt = current.CreatedAt,
            UpdatedAt = clock.GetUtcNow(),
            Version = current.Version + 1,
            Provenance = current.Provenance,
            CopiedFrom = current.CopiedFrom,
        };
        return await recipes.ReplaceAsync(
            householdId,
            restored,
            current.Version,
            command.Caller.AccountId,
            cancellationToken
        )
            ? Result.Ok(
                await RecipeReading.WithFoodsAsync(
                    restored,
                    householdId,
                    foods,
                    weights,
                    cancellationToken
                ) with
                {
                    Photo = await photos.FindAsync(householdId, restored.Id, cancellationToken),
                    CookLog = CookLogRules.Summarise(
                        await cookLog.ListAsync(householdId, restored.Id, cancellationToken)
                    ),
                }
            )
            : Result.Fail<Recipe>(new RecipeVersionConflict());
    }
}
