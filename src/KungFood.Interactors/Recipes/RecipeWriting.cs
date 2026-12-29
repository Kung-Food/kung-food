using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Repositories;
using Wolverine;

namespace KungFood.Interactors.Recipes;

/// <summary>Makes and changes a recipe, for a member and for an assistant.</summary>
internal static class RecipeWriting
{
    /// <summary>Makes a recipe, from an import when the command names one, and says what is left to do with the import's picture.</summary>
    internal static async Task<(Result<Recipe>, OutgoingMessages)> CreateAsync(
        CreateRecipe command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IImportRepository imports,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        Import? import = null;
        if (command.ImportId is { } importId)
        {
            import = await imports.FindAsync(householdId, importId, cancellationToken);
            if (import is null)
                return (Result.Fail<Recipe>(new NoSuchImport()), []);
            if (import.Status == ImportStatus.Saved)
                return (Result.Fail<Recipe>(new ImportAlreadySaved()), []);
            if (import is not { Status: ImportStatus.Drafted, Draft: not null, Snapshot: not null })
                return (Result.Fail<Recipe>(new ImportHasNoDraft()), []);
        }

        var now = clock.GetUtcNow();
        var built = RecipeBuilder.Build(
            Guid.CreateVersion7(),
            command.Title,
            command.IngredientGroups,
            command.StepGroups,
            RecipeIdentities.CreateForNewRecipe(),
            now,
            now,
            1,
            command.Facts
        );
        if (built.IsFailed)
            return (built, []);
        var linked = await SubRecipeLinkChecker.CheckAsync(
            householdId,
            built.Value,
            isNew: true,
            recipes,
            cancellationToken
        );
        if (linked.IsFailed)
            return (linked, []);

        var recipe = linked.Value with { Provenance = command.Provenance };
        ImportImage? held = null;
        if (import is not null)
        {
            recipe = recipe with
            {
                Provenance = new RecipeProvenance(
                    import.Snapshot!.FinalUrl,
                    import.Draft!.Method,
                    import.Id,
                    import.Snapshot.FetchedAt,
                    IngredientLineParser.Version,
                    import.Draft.AiModels.Count > 0
                        ? string.Join(", ", import.Draft.AiModels)
                        : null,
                    import.FileName,
                    DriveFileId: import.DriveFileId
                ),
            };
            if (!await imports.MarkSavedAsync(householdId, import.Id, recipe.Id, cancellationToken))
                return (Result.Fail<Recipe>(new ImportAlreadySaved()), []);
            held = await imports.TakeImageAsync(householdId, import.Id, cancellationToken);
        }

        await recipes.AddAsync(householdId, recipe, command.Caller.AccountId, cancellationToken);
        recipe = await RecipeReading.WithFoodsAsync(
            recipe,
            householdId,
            foods,
            weights,
            cancellationToken
        );
        if (held is not { State: ImportImageState.Kept } image)
            return (Result.Ok(recipe), []);

        // The import's original becomes the recipe's photo, so it is removed once, with the photo; the preview is only for review.
        if (!command.KeepPhoto)
            return (Result.Ok(recipe), [new RemovePhotoBlobs(command.Caller, image.Blobs)]);

        var photo = new RecipePhoto(
            Guid.CreateVersion7(),
            recipe.Id,
            image.Original!.Value,
            image.Format!.Value,
            image.Width,
            image.Height,
            RecipePhotoState.Processing,
            command.Caller.AccountId,
            now
        );
        await photos.ReplaceAsync(householdId, photo, cancellationToken);
        return (
            Result.Ok(recipe with { Photo = photo }),
            [
                new MakePhotoVariants(command.Caller, recipe.Id, photo.Id),
                new RemovePhotoBlobs(command.Caller, [image.Preview!.Value]),
            ]
        );
    }

    /// <summary>Saves a recipe as its next version, and answers it with its photo and what its cook log says.</summary>
    internal static async Task<Result<Recipe>> UpdateAsync(
        UpdateRecipe command,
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
        var saved = await RecipeSaving.UpdateAsync(
            householdId,
            new RecipeSavedBy(command.Caller.AccountId),
            command.RecipeId,
            command.Version,
            new RecipeContent(
                command.Title,
                command.IngredientGroups,
                command.StepGroups,
                command.Facts
            ),
            keepTags: false,
            recipes,
            clock,
            cancellationToken
        );
        if (saved.IsFailed)
            return saved;

        var updated = saved.Value;
        return Result.Ok(
            await RecipeReading.WithFoodsAsync(
                updated,
                householdId,
                foods,
                weights,
                cancellationToken
            ) with
            {
                Photo = await photos.FindAsync(householdId, updated.Id, cancellationToken),
                CookLog = CookLogRules.Summarise(
                    await cookLog.ListAsync(householdId, updated.Id, cancellationToken)
                ),
            }
        );
    }
}
