using System.Security.Cryptography;
using System.Text.Json;
using KungFood.Application.Imports;
using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
using KungFood.Domain.Storage;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;
using Wolverine.Runtime.Handlers;

namespace KungFood.Interactors.Imports;

/// <summary>Fetches what an import names and keeps it as its snapshot.</summary>
[WolverineHandler]
public static class ImportFetchHandlers
{
    /// <summary>
    /// Raises the time limit of a fetch above the handler's own budget, and runs a fetch again whose failure could not be recorded.
    /// </summary>
    public static void Configure(HandlerChain chain)
    {
        if (chain.MessageType != typeof(FetchImport))
            return;

        HandlerTimeBudget.RaiseLimit(chain);
        ImportFailureRecording.RetryWhenFailureCannotBeRecorded(chain);
    }

    public static async Task<OutgoingMessages> Handle(
        FetchImport command,
        IImportRepository imports,
        IPageFetcher fetcher,
        IVideoReader videos,
        IDocumentTextReader documents,
        IDocumentPictureReader pictures,
        IPaprikaRecipeReader paprika,
        HouseholdFiles blobs,
        TimeProvider clock,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        using var budget = new HandlerTimeBudget(ImportRules.FetchBudget, clock, cancellationToken);
        try
        {
            return await FetchAsync(
                command,
                imports,
                fetcher,
                videos,
                documents,
                pictures,
                paprika,
                blobs,
                clock,
                budget.Token
            );
        }
        catch (Exception failure) when (!cancellationToken.IsCancellationRequested)
        {
            await ImportFailureRecording.RecordFailureAsync(
                imports,
                budget,
                failure,
                logs.CreateLogger("KungFood.Imports"),
                "Import {ImportId} was not fetched in time.",
                "Import {ImportId} could not be fetched.",
                command.Caller.HouseholdId,
                command.ImportId,
                cancellationToken
            );
            return [];
        }
    }

    /// <summary>Fetches the page, video or file of a queued import and keeps it as its snapshot.</summary>
    private static async Task<OutgoingMessages> FetchAsync(
        FetchImport command,
        IImportRepository imports,
        IPageFetcher fetcher,
        IVideoReader videos,
        IDocumentTextReader documents,
        IDocumentPictureReader pictures,
        IPaprikaRecipeReader paprika,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        var import = await imports.FindAsync(householdId, command.ImportId, cancellationToken);
        // An earlier run can have marked the import and failed before it sent the next message.
        if (import is { Status: ImportStatus.Fetched })
            return [new BuildImportDraft(command.Caller, command.ImportId)];
        if (import is not { Status: ImportStatus.Queued })
            return [];

        if (
            import is { Kind: ImportSourceKind.File, Snapshot: { } paprikaSnapshot }
            && ImportSnapshotReading.IsPaprika(paprikaSnapshot)
        )
            return await FetchPaprikaAsync(
                command,
                paprikaSnapshot,
                imports,
                paprika,
                blobs,
                cancellationToken
            );
        if (import is { Kind: ImportSourceKind.File, Snapshot: { } fileSnapshot })
            return await FetchFileAsync(
                command,
                fileSnapshot,
                imports,
                documents,
                pictures,
                blobs,
                cancellationToken
            );
        if (import.SourceUrl is not { } sourceUrl)
            return [];

        if (
            YouTubeAddress.FindVideoId(sourceUrl) is { } videoId
            && await videos.ReadAsync(videoId, cancellationToken) is { } video
        )
            return await KeepSnapshotAsync(
                command,
                new FetchedPage(
                    JsonSerializer.SerializeToUtf8Bytes(video),
                    YouTubeAddress.BuildWatchUrl(video.Id),
                    ImportFileTypes.VideoContentType
                ),
                imports,
                blobs,
                clock,
                cancellationToken
            );

        var fetched = await fetcher.FetchAsync(sourceUrl, cancellationToken);
        if (fetched.IsFailed)
        {
            await imports.MarkFailedAsync(
                householdId,
                import.Id,
                fetched.Failure.Value,
                cancellationToken
            );
            return [];
        }

        return await KeepSnapshotAsync(
            command,
            fetched.Page,
            imports,
            blobs,
            clock,
            cancellationToken
        );
    }

    /// <summary>
    /// Stores what was fetched, marks the import as fetched and returns the message that drafts it. Removes the stored copy when the
    /// import can no longer be marked.
    /// </summary>
    private static async Task<OutgoingMessages> KeepSnapshotAsync(
        FetchImport command,
        FetchedPage page,
        IImportRepository imports,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(page.Content, page.ContentType),
            BlobKind.Import,
            cancellationToken
        );
        var snapshot = new ImportSnapshot(
            blob,
            page.FinalUrl,
            clock.GetUtcNow(),
            Convert.ToHexStringLower(SHA256.HashData(page.Content)),
            page.ContentType,
            page.Content.LongLength,
            page.Charset
        );
        if (
            await imports.MarkFetchedAsync(
                householdId,
                command.ImportId,
                snapshot,
                cancellationToken
            )
        )
            return [new BuildImportDraft(command.Caller, command.ImportId)];

        await blobs.RemoveAsync(householdId, blob, cancellationToken);
        return [];
    }

    private static async Task<OutgoingMessages> FetchPaprikaAsync(
        FetchImport command,
        ImportSnapshot snapshot,
        IImportRepository imports,
        IPaprikaRecipeReader paprika,
        HouseholdFiles blobs,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        var file = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The file of import {command.ImportId} is missing from the blob store."
            );
        var outcome = paprika.Read(file.Content, withPhotos: false);
        if (outcome.IsFailed || outcome.Recipes.Count == 0)
        {
            await imports.MarkFailedAsync(
                householdId,
                command.ImportId,
                outcome.Failure ?? ImportFailure.NothingReadable,
                cancellationToken
            );
            return [];
        }

        if (outcome is { Recipes.Count: 1, Skipped.Count: 0 })
            return await imports.MarkFetchedAsync(
                householdId,
                command.ImportId,
                snapshot,
                cancellationToken
            )
                ? [new BuildImportDraft(command.Caller, command.ImportId)]
                : [];

        await imports.MarkNeedsChoiceAsync(
            householdId,
            command.ImportId,
            snapshot,
            outcome.Recipes.Count,
            cancellationToken
        );
        return [];
    }

    private static async Task<OutgoingMessages> FetchFileAsync(
        FetchImport command,
        ImportSnapshot snapshot,
        IImportRepository imports,
        IDocumentTextReader documents,
        IDocumentPictureReader pictures,
        HouseholdFiles blobs,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        var file = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The file of import {command.ImportId} is missing from the blob store."
            );
        var kind = ImportFileTypes.FindKind(snapshot.ContentType);
        var outcome = ImportSnapshotReading.ReadDocumentText(documents, file, snapshot);
        if (
            outcome.IsFailed
            && kind is { } scanned
            && (scanned.IsPicture() || ImportScanReading.NeedsPictures(scanned, outcome.Failure))
        )
        {
            if (ImportScanReading.CheckPictureLimits(file.Content, scanned, pictures) is { } over)
            {
                await imports.MarkFailedAsync(
                    householdId,
                    command.ImportId,
                    over,
                    cancellationToken
                );
                return [];
            }
        }
        else if (outcome.IsFailed)
        {
            await imports.MarkFailedAsync(
                householdId,
                command.ImportId,
                outcome.Failure.Value,
                cancellationToken
            );
            return [];
        }

        if (!outcome.IsFailed && RecipeSplitter.FindSeveral(outcome.Text) is { Count: > 1 } found)
        {
            if (found.Count > ImportRules.MaxFoundRecipes)
                await imports.MarkFailedAsync(
                    householdId,
                    command.ImportId,
                    ImportFailure.TooManyRecipes,
                    cancellationToken
                );
            else
                await imports.MarkNeedsChoiceAsync(
                    householdId,
                    command.ImportId,
                    snapshot,
                    found.Count,
                    cancellationToken
                );
            return [];
        }

        return await imports.MarkFetchedAsync(
            householdId,
            command.ImportId,
            snapshot,
            cancellationToken
        )
            ? [new BuildImportDraft(command.Caller, command.ImportId)]
            : [];
    }
}
