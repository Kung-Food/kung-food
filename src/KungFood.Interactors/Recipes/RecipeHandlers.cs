using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.CookLog;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Eaters;
using KungFood.Interactors.Storage;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;

namespace KungFood.Interactors.Recipes;

/// <summary>Reads, creates, changes and deletes recipes.</summary>
[WolverineHandler]
public static class RecipeHandlers
{
    public static async Task<Result<IReadOnlyList<RecipeListing>>> Handle(
        ListRecipes query,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        ICookbookRepository cookbooks,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeViewRepository views,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        var search = query.Search?.Trim();
        if (search is { Length: > RecipeRules.SearchMaxLength })
            return Result.Fail<IReadOnlyList<RecipeListing>>(new SearchTooLong());
        var tagKeys = RecipeTags.ToKeys(RecipeTags.CleanAll(query.Tags)).Distinct().ToList();
        if (tagKeys.Count > RecipeTags.FilterMax)
            return Result.Fail<IReadOnlyList<RecipeListing>>(new TooManyTagFilters());

        if (
            query.CookbookId is { } cookbookId
            && await cookbooks.FindAsync(householdId, cookbookId, cancellationToken) is null
        )
            return Result.Fail<IReadOnlyList<RecipeListing>>(new NoSuchCookbook());

        var listed = string.IsNullOrEmpty(search)
            ? await recipes.ListAsync(householdId, tagKeys, query.CookbookId, cancellationToken)
            : await recipes.SearchAsync(
                householdId,
                search,
                RecipeRules.SearchResultLimit,
                tagKeys,
                query.CookbookId,
                query.Order,
                cancellationToken
            );
        var byRecipe = (await photos.ListAsync(householdId, cancellationToken)).ToDictionary(p =>
            p.RecipeId
        );
        var cookbookIds = (
            await cookbooks.ListMembershipsAsync(householdId, cancellationToken)
        ).ToLookup(m => m.RecipeId, m => m.CookbookId);
        var viewed = await views.ListTimesAsync(
            householdId,
            query.Caller.AccountId,
            cancellationToken
        );
        var cooked = await RecipeListingCooking.AddCookingAsync(
            householdId,
            listed,
            cookLog,
            households,
            eaters,
            cancellationToken
        );
        return Result.Ok<IReadOnlyList<RecipeListing>>([
            .. cooked.Select(r =>
                r with
                {
                    Photo = byRecipe.GetValueOrDefault(r.Id),
                    CookbookIds = cookbookIds.Contains(r.Id) ? [.. cookbookIds[r.Id]] : null,
                    LastViewedAt = viewed.TryGetValue(r.Id, out var at) ? at : null,
                }
            ),
        ]);
    }

    public static async Task<Result<DateTimeOffset>> Handle(
        RecordRecipeView command,
        IRecipeViewRepository views,
        TimeProvider clock,
        CancellationToken cancellationToken
    ) =>
        await views.RecordAsync(
            command.Caller.HouseholdId,
            command.Caller.AccountId,
            command.RecipeId,
            clock.GetUtcNow(),
            cancellationToken
        )
            is { } viewedAt
            ? Result.Ok(viewedAt)
            : Result.Fail<DateTimeOffset>(new NoSuchRecipe());

    public static async Task<Result<Recipe>> Handle(
        GetRecipe query,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await recipes.FindAsync(householdId, query.RecipeId, cancellationToken) is not { } found
        )
            return Result.Fail<Recipe>(new NoSuchRecipe());

        var roster = await EaterRoster.ReadAsync(
            householdId,
            households,
            eaters,
            cancellationToken
        );
        var foodsToCheck = await RecipeFoodsToCheck.ReadAsync(
            householdId,
            roster,
            [found.Id],
            recipes,
            foods,
            cancellationToken
        );
        return Result.Ok(
            RecipeReading.AnnotateFoods(
                found,
                await foods.GetAsync(cancellationToken),
                roster,
                await weights.ListAsync(householdId, cancellationToken),
                foodsToCheck.GetValueOrDefault(found.Id, [])
            ) with
            {
                Photo = await photos.FindAsync(householdId, query.RecipeId, cancellationToken),
                CookLog = CookLogRules.Summarise(
                    await cookLog.ListAsync(householdId, query.RecipeId, cancellationToken)
                ),
            }
        );
    }

    public static async Task<Result<ScaledRecipe>> Handle(
        GetScaledRecipe query,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        CancellationToken cancellationToken
    )
    {
        if (
            await recipes.FindAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            is not { } found
        )
            return Result.Fail<ScaledRecipe>(new NoSuchRecipe());

        var factor = ResolveScaleFactor(found, query);
        if (factor.IsFailed)
            return factor.ToResult<ScaledRecipe>();

        var recipe = await RecipeReading.WithFoodsAsync(
            found,
            query.Caller.HouseholdId,
            foods,
            weights,
            cancellationToken
        ) with
        {
            Photo = await photos.FindAsync(query.Caller.HouseholdId, found.Id, cancellationToken),
        };
        return Result.Ok(RecipeScaling.Scale(recipe, factor.Value, query.Units));
    }

    public static async Task<Result<PrintableRecipe>> Handle(
        GetPrintableRecipe query,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await recipes.FindAsync(householdId, query.RecipeId, cancellationToken) is not { } found
        )
            return Result.Fail<PrintableRecipe>(new NoSuchRecipe());

        var factor = query.Scale is null
            ? Rational.One
            : IngredientLineParser.ParseAmount(query.Scale) ?? Rational.Zero;
        if (!RecipeAmounts.IsScale(factor))
            return Result.Fail<PrintableRecipe>(
                new RecipeScaleInvalid(
                    "The scale must be an exact amount above 0, such as 3/2, 2 or 1.5."
                )
            );

        var recipe = await RecipeReading.WithFoodsAsync(
            found,
            householdId,
            foods,
            weights,
            cancellationToken
        ) with
        {
            Photo = await photos.FindAsync(householdId, found.Id, cancellationToken),
        };
        return Result.Ok(
            new PrintableRecipe(
                recipe,
                factor,
                RecipeAmounts.ShowIngredients(recipe, factor, query.View)
            )
        );
    }

    private static Result<Rational> ResolveScaleFactor(Recipe recipe, GetScaledRecipe query)
    {
        if (query.Scale is not null && query.Servings is not null)
            return Result.Fail<Rational>(
                new RecipeScaleInvalid("Give a scale or a number of servings, not both.")
            );
        if (query.Servings is not null)
        {
            if (recipe.Yield is not { Amount: { } baseAmount })
                return Result.Fail<Rational>(
                    new RecipeScaleInvalid(
                        "This recipe's yield has no amount, so it cannot be scaled by servings. Give a scale such as 3/2 instead."
                    )
                );
            if (
                IngredientLineParser.ParseAmount(query.Servings) is not { } wanted
                || wanted.Sign <= 0
            )
                return Result.Fail<Rational>(
                    new RecipeScaleInvalid("Servings must be a number above 0, such as 6 or 4.5.")
                );
            var byServings = ServingsScale.CalculateFactor(baseAmount, wanted);
            return RecipeScaling.IsAllowed(byServings)
                ? Result.Ok(byServings)
                : Result.Fail<Rational>(
                    new RecipeScaleInvalid(
                        "That number of servings is too far from the recipe's yield."
                    )
                );
        }

        if (query.Scale is null)
            return Result.Ok(Rational.One);
        return
            IngredientLineParser.ParseAmount(query.Scale) is { } scale
            && RecipeScaling.IsAllowed(scale)
            ? Result.Ok(scale)
            : Result.Fail<Rational>(
                new RecipeScaleInvalid(
                    "The scale must be an exact amount above 0 and at most a million, such as 3/2, 2 or 1.5."
                )
            );
    }

    public static Task<(Result<Recipe>, OutgoingMessages)> Handle(
        CreateRecipe command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IImportRepository imports,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        TimeProvider clock,
        CancellationToken cancellationToken
    ) =>
        RecipeWriting.CreateAsync(
            command,
            recipes,
            photos,
            imports,
            foods,
            weights,
            clock,
            cancellationToken
        );

    public static Task<Result<Recipe>> Handle(
        UpdateRecipe command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        TimeProvider clock,
        CancellationToken cancellationToken
    ) =>
        RecipeWriting.UpdateAsync(
            command,
            recipes,
            photos,
            cookLog,
            foods,
            weights,
            clock,
            cancellationToken
        );

    public static async Task<(Result, OutgoingMessages)> Handle(
        DeleteRecipe command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IImportRepository imports,
        HouseholdFiles blobs,
        TimeProvider clock,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        var import = await imports.FindByRecipeAsync(
            householdId,
            command.RecipeId,
            cancellationToken
        );
        var photo = await photos.FindAsync(householdId, command.RecipeId, cancellationToken);
        var removed = await recipes.RemoveAsync(householdId, command.RecipeId, cancellationToken);
        var marked =
            import is not null
            && await imports.MarkRecipeDeletedAsync(
                householdId,
                import.Id,
                command.Caller.AccountId,
                clock.GetUtcNow(),
                cancellationToken
            );
        if (!removed && !marked)
            return (Result.Fail(new NoSuchRecipe()), []);

        if (marked && import!.Snapshot is { } snapshot)
        {
            try
            {
                await blobs.RemoveAsync(householdId, snapshot.Blob, cancellationToken);
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                logs.CreateLogger("KungFood.Recipes")
                    .LogError(
                        failure,
                        "The snapshot {Blob} of import {ImportId} was not removed after its recipe was deleted.",
                        snapshot.Blob.Value,
                        import.Id
                    );
            }
        }

        var leftover = marked
            ? await imports.TakeImageAsync(householdId, import!.Id, cancellationToken)
            : null;
        IReadOnlyList<BlobId> blobsToRemove = [.. photo?.Blobs ?? [], .. leftover?.Blobs ?? []];
        return (
            Result.Ok(),
            blobsToRemove.Count > 0 ? [new RemovePhotoBlobs(command.Caller, blobsToRemove)] : []
        );
    }
}
