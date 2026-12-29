using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Domain.Archives;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.RecipePhotos;
using KungFood.Interactors.RecipePhotos;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace KungFood.Interactors.Archives;

/// <summary>
/// Brings the recipes, photos and cookbooks of one archive into a household. Everything is read inside the call: the repositories belong to the
/// handler that made it. Nothing is added until the whole archive has been unpacked once within its guards. A restore that was already running
/// was stopped part way, so this also adds what the stop left out.
/// </summary>
internal sealed class ArchiveRestorer(
    Caller caller,
    ArchiveRestore restore,
    IRecipeRepository recipes,
    IRecipePhotoRepository photos,
    ICookbookRepository cookbooks,
    ICookLogRepository cookLog,
    IHouseholdRepository households,
    IEaterRepository eaters,
    IArchiveRestoreRepository restores,
    IImageProcessor images,
    HouseholdFiles blobs,
    TimeProvider clock,
    ILogger log
)
{
    public async Task<ArchiveRestoreSummary> RunAsync(
        byte[] content,
        OutgoingMessages messages,
        CancellationToken cancellationToken
    )
    {
        await using var layout = await ArchiveInspector.OpenAsync(content, cancellationToken);
        var check = new UnpackBudget();
        foreach (var entry in layout.Readable)
            await ArchiveEntryReader.DrainAsync(entry, check, cancellationToken);

        var householdId = caller.HouseholdId;
        var budget = new UnpackBudget();
        var household = new DuplicateRecipeFinder(householdId, recipes);
        var logs = new CookLogRestorer(
            householdId,
            caller.AccountId,
            clock.GetUtcNow(),
            await households.FindAsync(householdId, cancellationToken) is { } current
                ? EaterRules.BuildRoster(
                    current,
                    await eaters.ListAsync(householdId, cancellationToken)
                )
                : [],
            cookLog
        );
        Dictionary<string, Guid> recipeByPath = new(StringComparer.Ordinal);
        List<ArchiveUnreadable> unreadable = [];
        int added = 0,
            alreadyHere = 0,
            photosAdded = 0;

        var resumed = restore.Status == ArchiveRestoreStatus.Running;
        if (restore.RecipesDone == 0)
            await restores.RecordProgressAsync(
                householdId,
                restore.Id,
                layout.Recipes.Count,
                0,
                cancellationToken
            );
        for (var i = 0; i < layout.Recipes.Count; i++)
        {
            var entry = layout.Recipes[i];
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var bytes = await ArchiveEntryReader.ReadAsync(entry, budget, cancellationToken);
                var read = ArchiveRecipeReader.Read(bytes, clock.GetUtcNow());
                if (await household.FindSameAsync(read.Recipe, cancellationToken) is { } existing)
                {
                    var metEarlier = recipeByPath.ContainsValue(existing);
                    recipeByPath[entry.FullName] = existing;
                    alreadyHere++;
                    if (
                        resumed
                        && i == restore.RecipesDone
                        && !metEarlier
                        && await recipes.FindAsync(householdId, existing, cancellationToken)
                            is { } held
                        && held.CreatedAt >= restore.StartedAt
                        && await CompleteRecipeAsync(
                            layout,
                            read with
                            {
                                Recipe = held,
                            },
                            logs,
                            entry.FullName,
                            budget,
                            messages,
                            unreadable,
                            cancellationToken
                        )
                    )
                        photosAdded++;
                }
                else
                {
                    await recipes.AddAsync(
                        householdId,
                        read.Recipe,
                        caller.AccountId,
                        cancellationToken
                    );
                    household.Remember(read.Recipe);
                    recipeByPath[entry.FullName] = read.Recipe.Id;
                    added++;
                    if (
                        read.PhotoPath is not null
                        && await AddPhotoAsync(
                            layout,
                            read,
                            entry.FullName,
                            budget,
                            messages,
                            unreadable,
                            cancellationToken
                        )
                    )
                        photosAdded++;
                    await AddCookLogAsync(
                        layout,
                        logs,
                        entry.FullName,
                        read.Recipe.Id,
                        0,
                        budget,
                        unreadable,
                        cancellationToken
                    );
                }
            }
            catch (ArchiveFileException bad)
            {
                unreadable.Add(new(entry.FullName, bad.Message));
            }
            catch (Exception failure)
                when (failure is not (OperationCanceledException or ArchiveGuardException))
            {
                log.LogError(
                    failure,
                    "The recipe file {File} of archive {RestoreId} could not be saved.",
                    entry.FullName,
                    restore.Id
                );
                unreadable.Add(new(entry.FullName, "This recipe could not be saved."));
            }

            if (i + 1 > restore.RecipesDone)
                await restores.RecordProgressAsync(
                    householdId,
                    restore.Id,
                    layout.Recipes.Count,
                    i + 1,
                    cancellationToken
                );
        }

        var books = new CookbookRestorer(householdId, cookbooks, clock.GetUtcNow());
        if (layout.Cookbooks is { } cookbooksEntry)
        {
            try
            {
                await books.ApplyAsync(
                    await ArchiveEntryReader.ReadAsync(cookbooksEntry, budget, cancellationToken),
                    recipeByPath,
                    cancellationToken
                );
            }
            catch (Exception failure)
                when (failure is not (OperationCanceledException or ArchiveGuardException))
            {
                log.LogError(
                    failure,
                    "The cookbooks of archive {RestoreId} could not be saved.",
                    restore.Id
                );
                books.Unreadable.Add(
                    new(ArchiveRules.Cookbooks, "The cookbooks could not be saved.")
                );
            }
        }

        return new ArchiveRestoreSummary(
            added,
            alreadyHere,
            photosAdded,
            [.. unreadable, .. books.Unreadable],
            books.Made,
            books.Filled
        );
    }

    /// <summary>
    /// Gives a recipe a stopped run had added but not finished the photo and the cook log entries it lacks. True when a photo was added.
    /// </summary>
    private async Task<bool> CompleteRecipeAsync(
        ArchiveLayout layout,
        ArchivedRecipe read,
        CookLogRestorer logs,
        string recipeFile,
        UnpackBudget budget,
        OutgoingMessages messages,
        List<ArchiveUnreadable> unreadable,
        CancellationToken cancellationToken
    )
    {
        var householdId = caller.HouseholdId;
        var recipeId = read.Recipe.Id;
        var added =
            read.PhotoPath is not null
            && await photos.FindAsync(householdId, recipeId, cancellationToken) is null
            && await AddPhotoAsync(
                layout,
                read,
                recipeFile,
                budget,
                messages,
                unreadable,
                cancellationToken
            );
        await AddCookLogAsync(
            layout,
            logs,
            recipeFile,
            recipeId,
            (await cookLog.ListAsync(householdId, recipeId, cancellationToken)).Count,
            budget,
            unreadable,
            cancellationToken
        );
        return added;
    }

    private async Task AddCookLogAsync(
        ArchiveLayout layout,
        CookLogRestorer logs,
        string recipeFile,
        Guid recipeId,
        int alreadyThere,
        UnpackBudget budget,
        List<ArchiveUnreadable> unreadable,
        CancellationToken cancellationToken
    )
    {
        var path =
            $"{ArchiveRules.CookLogFolder}{recipeFile[ArchiveRules.RecipesFolder.Length..^".jsonld".Length]}.json";
        if (!layout.CookLogs.TryGetValue(path, out var file))
            return;

        try
        {
            var bytes = await ArchiveEntryReader.ReadAsync(file, budget, cancellationToken);
            if (await logs.AddAsync(bytes, recipeId, alreadyThere, cancellationToken) is { } reason)
                unreadable.Add(new(path, reason));
        }
        catch (Exception failure)
            when (failure is not (OperationCanceledException or ArchiveGuardException))
        {
            log.LogError(
                failure,
                "The cook log {File} of archive {RestoreId} could not be saved.",
                path,
                restore.Id
            );
            unreadable.Add(new(path, "This cook log could not be saved."));
        }
    }

    private async Task<bool> AddPhotoAsync(
        ArchiveLayout layout,
        ArchivedRecipe read,
        string recipeFile,
        UnpackBudget budget,
        OutgoingMessages messages,
        List<ArchiveUnreadable> unreadable,
        CancellationToken cancellationToken
    )
    {
        if (!layout.Photos.TryGetValue(read.PhotoPath!, out var photo))
        {
            unreadable.Add(new(recipeFile, "Its photo is not in the archive."));
            return false;
        }

        var bytes = await ArchiveEntryReader.ReadAsync(photo, budget, cancellationToken);
        var command = new AddRecipePhoto(caller, read.Recipe.Id, bytes);
        var (added, outgoing) = await RecipePhotoStoring.AddAsync(
            command,
            recipes,
            photos,
            images,
            blobs,
            clock,
            cancellationToken
        );
        if (added.IsFailed)
        {
            unreadable.Add(new(photo.FullName, "This is not a photo that can be used."));
            return false;
        }

        foreach (var message in outgoing)
            messages.Add(message);
        return true;
    }
}
