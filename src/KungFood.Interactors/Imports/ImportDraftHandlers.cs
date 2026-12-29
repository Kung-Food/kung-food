using System.Text;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
using KungFood.Interactors.Models;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;
using Wolverine.Runtime.Handlers;

namespace KungFood.Interactors.Imports;

/// <summary>Reads a snapshot into the draft a member reviews.</summary>
[WolverineHandler]
public static class ImportDraftHandlers
{
    /// <summary>
    /// Raises the time limit of drafting above the handler's own budget, and runs a drafting again whose failure could not be recorded.
    /// </summary>
    public static void Configure(HandlerChain chain)
    {
        if (chain.MessageType != typeof(BuildImportDraft))
            return;

        HandlerTimeBudget.RaiseLimit(chain);
        ImportFailureRecording.RetryWhenFailureCannotBeRecorded(chain);
    }

    public static async Task<OutgoingMessages> Handle(
        BuildImportDraft command,
        IImportRepository imports,
        IRecipeRepository recipes,
        HouseholdFiles blobs,
        IRecipePageReader reader,
        IReadableTextExtractor readable,
        IDocumentTextReader documents,
        IDocumentPictureReader pictures,
        IPaprikaRecipeReader paprika,
        IImageProcessor images,
        ModelCaller models,
        TimeProvider clock,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        using var budget = new HandlerTimeBudget(
            ImportRules.ReadBudget + ImportModelFallback.MostModelCalls * models.RequestTimeout,
            clock,
            cancellationToken
        );
        try
        {
            return await DraftAsync(
                command,
                imports,
                recipes,
                blobs,
                reader,
                readable,
                documents,
                pictures,
                paprika,
                images,
                models,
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
                "Import {ImportId} was not read in time.",
                "Import {ImportId} could not be read.",
                command.Caller.HouseholdId,
                command.ImportId,
                cancellationToken
            );
            return [];
        }
    }

    /// <summary>Reads the snapshot of a fetched import into its draft, or marks why it cannot be.</summary>
    private static async Task<OutgoingMessages> DraftAsync(
        BuildImportDraft command,
        IImportRepository imports,
        IRecipeRepository recipes,
        HouseholdFiles blobs,
        IRecipePageReader reader,
        IReadableTextExtractor readable,
        IDocumentTextReader documents,
        IDocumentPictureReader pictures,
        IPaprikaRecipeReader paprika,
        IImageProcessor images,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not {
                Status: ImportStatus.Fetched or ImportStatus.Drafted,
                Snapshot: { } snapshot
            } import
        )
            return [];

        var page = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The snapshot of import {command.ImportId} is missing from the blob store."
            );
        ExtractedRecipe? recipe = null;
        ImportDraft? draft = null;
        Func<string> readableText = () => "";
        var paprikaPhoto = false;
        if (import.Kind == ImportSourceKind.File && ImportSnapshotReading.IsPaprika(snapshot))
        {
            if (ImportSnapshotReading.ReadPaprikaRecipe(paprika, page, snapshot) is not { } entry)
            {
                await imports.MarkFailedAsync(
                    householdId,
                    command.ImportId,
                    ImportFailure.Unreadable,
                    cancellationToken
                );
                return [];
            }

            paprikaPhoto = entry.Photo is not null;
            draft = ImportDraft.From(PaprikaRecipes.ToExtracted(entry));
        }
        else if (import.Kind == ImportSourceKind.Text)
        {
            (recipe, readableText) = ReadPastedText(page);
        }
        else if (import.Kind == ImportSourceKind.File)
        {
            var outcome = ImportSnapshotReading.ReadDocumentText(documents, page, snapshot);
            var kind = ImportFileTypes.FindKind(snapshot.ContentType);
            if (
                outcome.IsFailed
                && kind is { } scanned
                && (
                    scanned.IsPicture() || ImportScanReading.NeedsPictures(scanned, outcome.Failure)
                )
            )
            {
                var (read, failure) = await ImportScanReading.ReadAsync(
                    command.Caller,
                    page.Content,
                    scanned,
                    pictures,
                    images,
                    models,
                    cancellationToken
                );
                if (read is null)
                {
                    await imports.MarkFailedAsync(
                        householdId,
                        command.ImportId,
                        failure!.Value,
                        cancellationToken
                    );
                    return [];
                }

                draft = read;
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
            else
            {
                (recipe, readableText) = ReadDocumentRecipe(outcome.Text);
            }
        }
        else
        {
            (recipe, readableText) = ReadRecipePage(page, snapshot, reader, readable);
        }

        if (!(import.Kind == ImportSourceKind.File && ImportSnapshotReading.IsPaprika(snapshot)))
            draft ??= await ImportModelFallback.DraftAsync(
                command.Caller,
                recipe,
                readableText,
                snapshot.FinalUrl,
                models,
                cancellationToken
            );
        // A video's title is always known, so a title alone says nothing was read.
        if (
            snapshot.ContentType == ImportFileTypes.VideoContentType
            && draft is { IngredientGroups.Count: 0, StepGroups.Count: 0 }
        )
            draft = null;
        if (draft is not null)
        {
            draft = await WithDuplicatesAsync(
                householdId,
                draft,
                import,
                recipes,
                cancellationToken
            );
            var wantsImage =
                import is { Image: null }
                && (
                    (import.Kind == ImportSourceKind.Url && draft.ImageUrl is not null)
                    || paprikaPhoto
                );
            var drafted = await imports.MarkDraftedAsync(
                householdId,
                command.ImportId,
                draft,
                wantsImage,
                cancellationToken
            );
            return wantsImage && drafted
                ? [new FetchImportImage(command.Caller, command.ImportId)]
                : [];
        }

        await imports.MarkFailedAsync(
            householdId,
            command.ImportId,
            ImportFailure.NothingReadable,
            cancellationToken
        );
        return [];
    }

    public static async Task<Result> Handle(
        ReadImportWithAi command,
        IImportRepository imports,
        IRecipeRepository recipes,
        HouseholdFiles blobs,
        IRecipePageReader reader,
        IReadableTextExtractor readable,
        IDocumentTextReader documents,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not { } import
        )
            return Result.Fail(new NoSuchImport());
        if (import.Status == ImportStatus.Saved)
            return Result.Fail(new ImportAlreadySaved());
        if (
            import
            is not { Status: ImportStatus.Drafted, Draft: { } current, Snapshot: { } snapshot }
        )
            return Result.Fail(new ImportHasNoDraft());
        if (current.Method is ExtractionSource.ImageRead or ExtractionSource.PaprikaFile)
            return Result.Fail(new ImportHasNoText());

        var page = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The snapshot of import {command.ImportId} is missing from the blob store."
            );
        ExtractedRecipe? recipe;
        Func<string> readableText;
        if (import.Kind == ImportSourceKind.Text)
            (recipe, readableText) = ReadPastedText(page);
        else if (import.Kind == ImportSourceKind.Url)
            (recipe, readableText) = ReadRecipePage(page, snapshot, reader, readable);
        else if (
            ImportSnapshotReading.ReadDocumentText(documents, page, snapshot) is
            { IsFailed: false } outcome
        )
            (recipe, readableText) = ReadDocumentRecipe(outcome.Text);
        else
            return Result.Fail(new ImportHasNoText());

        var read = await ImportModelFallback.RereadAsync(
            command.Caller,
            recipe,
            readableText(),
            snapshot.FinalUrl,
            models,
            cancellationToken
        );
        if (read.IsFailed)
            return Result.Fail(read.Errors);

        var draft = await WithDuplicatesAsync(
            householdId,
            read.Value,
            import,
            recipes,
            cancellationToken
        );
        return await imports.MarkDraftedAsync(
            householdId,
            command.ImportId,
            draft,
            cancellationToken: cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new ImportHasNoDraft());
    }

    private static (ExtractedRecipe?, Func<string>) ReadPastedText(Blob page)
    {
        var text = Encoding.UTF8.GetString(page.Content);
        return (PastedTextReader.Read(text), () => ReadableText.Cut(text));
    }

    private static (ExtractedRecipe?, Func<string>) ReadDocumentRecipe(string text) =>
        (PastedTextReader.Read(text) with { Method = ExtractionSource.DocumentText }, () =>
            ReadableText.Cut(text)
        );

    private static (ExtractedRecipe?, Func<string>) ReadRecipePage(
        Blob page,
        ImportSnapshot snapshot,
        IRecipePageReader reader,
        IReadableTextExtractor readable
    )
    {
        if (snapshot.ContentType == ImportFileTypes.VideoContentType)
        {
            var video = JsonSerializer.Deserialize<Video>(page.Content)!;
            return (VideoReading.CreateExtractedRecipe(video), () => VideoReading.BuildText(video));
        }

        var html = PageText.Decode(page.Content, snapshot.Charset);
        return (reader.Read(html, snapshot.FinalUrl!), () => readable.ExtractText(html));
    }

    private static async Task<ImportDraft> WithDuplicatesAsync(
        Guid householdId,
        ImportDraft draft,
        Import import,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var known = await recipes.ListFingerprintsAsync(
            householdId,
            DuplicateCheck.RecipesCompared,
            cancellationToken
        );
        return draft with
        {
            Duplicates = DuplicateCheck.Find(
                draft,
                new[] { import.SourceUrl, import.Snapshot?.FinalUrl }.OfType<Uri>(),
                known
            ),
        };
    }
}
