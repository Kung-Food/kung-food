using FluentResults;
using KungFood.Application.Archives;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Storage;
using KungFood.Domain.Archives;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Storage;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;
using Wolverine.Runtime.Handlers;

namespace KungFood.Interactors.Archives;

/// <summary>Brings an archive back into a household and reads how that is going.</summary>
[WolverineHandler]
public static class ArchivesHandlers
{
    /// <summary>Raises the time limit of a restore above the handler's own budget.</summary>
    public static void Configure(HandlerChain chain)
    {
        if (chain.MessageType == typeof(RunArchiveRestore))
            HandlerTimeBudget.RaiseLimit(chain);
    }

    public static async Task<(Result<ArchiveRestore>, OutgoingMessages)> Handle(
        StartArchiveRestore command,
        IArchiveRestoreRepository restores,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await using var _ = await ArchiveInspector.OpenAsync(
                command.Content,
                cancellationToken
            );
        }
        catch (ArchiveGuardException refused)
        {
            return (Result.Fail<ArchiveRestore>(new ArchiveRefused(refused.Problem)), []);
        }

        var householdId = command.Caller.HouseholdId;
        if (!await quotas.FitsAsync(householdId, command.Content.LongLength, cancellationToken))
            return (Result.Fail<ArchiveRestore>(new StorageQuotaReached()), []);

        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(command.Content, "application/zip"),
            BlobKind.Archive,
            cancellationToken
        );
        var restore = new ArchiveRestore(
            Guid.CreateVersion7(),
            command.Caller.AccountId,
            clock.GetUtcNow(),
            ArchiveRules.CleanFileName(command.FileName),
            command.Content.LongLength,
            ArchiveRestoreStatus.Queued,
            blob
        );
        try
        {
            await restores.AddAsync(householdId, restore, cancellationToken);
        }
        catch
        {
            await blobs.RemoveAsync(householdId, blob, CancellationToken.None);
            throw;
        }
        return (Result.Ok(restore), [new RunArchiveRestore(command.Caller, restore.Id)]);
    }

    public static async Task<OutgoingMessages> Handle(
        RunArchiveRestore command,
        IArchiveRestoreRepository restores,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookbookRepository cookbooks,
        ICookLogRepository cookLog,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IImageProcessor images,
        HouseholdFiles blobs,
        TimeProvider clock,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        OutgoingMessages messages = [];
        var householdId = command.Caller.HouseholdId;
        var found = await restores.FindAsync(householdId, command.RestoreId, cancellationToken);
        if (found is { Status: ArchiveRestoreStatus.Done or ArchiveRestoreStatus.Failed })
            return await ListPhotoMessagesAsync(command.Caller, photos, cancellationToken);
        if (
            found
                is not {
                    Status: ArchiveRestoreStatus.Queued or ArchiveRestoreStatus.Running
                } restore
            || !await restores.MarkRunningAsync(householdId, restore.Id, cancellationToken)
        )
            return messages;

        var log = logs.CreateLogger("KungFood.Archives");
        ArchiveRestoreSummary? summary = null;
        var failure = ArchiveProblem.Unexpected;
        using var budget = new HandlerTimeBudget(
            ArchiveRules.RestoreBudget,
            clock,
            cancellationToken
        );
        try
        {
            if (restore.Status == ArchiveRestoreStatus.Running)
                messages.AddRange(
                    await ListPhotoMessagesAsync(command.Caller, photos, budget.Token)
                );
            if (
                restore.Blob is { } held
                && await blobs.ReadAsync(householdId, held, budget.Token) is { } upload
            )
                summary = await new ArchiveRestorer(
                    command.Caller,
                    restore,
                    recipes,
                    photos,
                    cookbooks,
                    cookLog,
                    households,
                    eaters,
                    restores,
                    images,
                    blobs,
                    clock,
                    log
                ).RunAsync(upload.Content, messages, budget.Token);
        }
        catch (ArchiveGuardException refused)
        {
            failure = refused.Problem;
        }
        catch (Exception broken) when (!cancellationToken.IsCancellationRequested)
        {
            if (budget.Token.IsCancellationRequested)
                log.LogWarning(
                    broken,
                    "Archive {RestoreId} was not brought in within {Budget}.",
                    restore.Id,
                    ArchiveRules.RestoreBudget
                );
            else
                log.LogError(broken, "Archive {RestoreId} could not be brought in.", restore.Id);
        }

        var at = clock.GetUtcNow();
        if (summary is not null)
            await restores.MarkDoneAsync(householdId, restore.Id, summary, at, cancellationToken);
        else
            await restores.MarkFailedAsync(householdId, restore.Id, failure, at, cancellationToken);

        if (restore.Blob is { } kept)
        {
            try
            {
                await blobs.RemoveAsync(householdId, kept, CancellationToken.None);
            }
            catch (Exception stuck)
            {
                log.LogError(
                    stuck,
                    "The upload {Blob} of archive {RestoreId} was not removed.",
                    kept.Value,
                    restore.Id
                );
            }
        }
        return messages;
    }

    /// <summary>
    /// Lists the message that makes the sizes of each of the household's photos still processing, because a stopped run loses the ones it
    /// had yet to send.
    /// </summary>
    private static async Task<OutgoingMessages> ListPhotoMessagesAsync(
        Caller caller,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        OutgoingMessages messages = [];
        messages.AddRange(
            (await photos.ListAsync(caller.HouseholdId, cancellationToken))
                .Where(photo => photo.State == RecipePhotoState.Processing)
                .Select(photo => new MakePhotoVariants(caller, photo.RecipeId, photo.Id))
        );
        return messages;
    }

    public static async Task<Result<ArchiveRestore>> Handle(
        GetArchiveRestore query,
        IArchiveRestoreRepository restores,
        CancellationToken cancellationToken
    ) =>
        await restores.FindAsync(query.Caller.HouseholdId, query.RestoreId, cancellationToken)
            is { } restore
            ? Result.Ok(restore)
            : Result.Fail<ArchiveRestore>(new NoSuchArchiveRestore());

    public static async Task<IReadOnlyList<ArchiveRestore>> Handle(
        ListArchiveRestores query,
        IArchiveRestoreRepository restores,
        CancellationToken cancellationToken
    ) =>
        await restores.ListAsync(
            query.Caller.HouseholdId,
            ArchiveRules.ListLimit,
            cancellationToken
        );
}
