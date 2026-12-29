using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.RecipePhotos;
using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Storage;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;
using Wolverine.Runtime.Handlers;

namespace KungFood.Interactors.Imports;

/// <summary>Copies an import's picture and serves the pictures of an import.</summary>
[WolverineHandler]
public static class ImportImageHandlers
{
    /// <summary>Raises the time limit of copying a picture above the handler's own budget.</summary>
    public static void Configure(HandlerChain chain)
    {
        if (chain.MessageType == typeof(FetchImportImage))
            HandlerTimeBudget.RaiseLimit(chain);
    }

    public static async Task<OutgoingMessages> Handle(
        FetchImportImage command,
        IImportRepository imports,
        IPageFetcher fetcher,
        IPaprikaRecipeReader paprika,
        IImageProcessor images,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        ILoggerFactory logs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not {
                Status: ImportStatus.Drafted,
                Image.State: ImportImageState.Fetching,
                Snapshot: { } snapshot
            } import
        )
            return [];

        var ofFile =
            import.Kind == ImportSourceKind.File && ImportSnapshotReading.IsPaprika(snapshot);
        if (!ofFile && (snapshot.FinalUrl is null || import.Draft?.ImageUrl is null))
            return [];

        var made = new List<BlobId>();
        using var budget = new HandlerTimeBudget(ImportRules.ImageBudget, clock, cancellationToken);
        try
        {
            (ImportImage? Image, ImportImageFailure? Failure) kept =
                await quotas.IsReachedAsync(householdId, budget.Token)
                    ? (null, ImportImageFailure.StorageFull)
                : ofFile
                    ? await KeepPaprikaPhotoAsync(
                        paprika,
                        snapshot,
                        images,
                        blobs,
                        householdId,
                        made,
                        budget.Token
                    )
                : await CopyImageAsync(
                    import.Draft!.ImageUrl!,
                    snapshot.FinalUrl!,
                    fetcher,
                    images,
                    blobs,
                    householdId,
                    made,
                    budget.Token
                );
            var recorded = kept.Failure is { } failure
                ? await imports.MarkImageFailedAsync(
                    householdId,
                    command.ImportId,
                    failure,
                    cancellationToken
                )
                : await imports.MarkImageKeptAsync(
                    householdId,
                    command.ImportId,
                    kept.Image!,
                    cancellationToken
                );
            return recorded ? [] : await RemoveMadeBlobsAsync();
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            await RemoveMadeBlobsAsync();
            throw;
        }
        catch (Exception late) when (budget.IsFromTime(late))
        {
            logs.CreateLogger("KungFood.Imports")
                .LogWarning(
                    late,
                    "The photo of import {ImportId} was not copied in time.",
                    command.ImportId
                );
            var messages = await RemoveMadeBlobsAsync();
            await imports.MarkImageFailedAsync(
                householdId,
                command.ImportId,
                ImportImageFailure.TimedOut,
                cancellationToken
            );
            return messages;
        }
        catch (Exception failure)
        {
            logs.CreateLogger("KungFood.Imports")
                .LogError(
                    failure,
                    "The photo of import {ImportId} could not be copied.",
                    command.ImportId
                );
            var messages = await RemoveMadeBlobsAsync();
            await imports.MarkImageFailedAsync(
                householdId,
                command.ImportId,
                ImportImageFailure.Unavailable,
                CancellationToken.None
            );
            return messages;
        }

        /// <summary>Removes this attempt's blobs; those the store refuses go to a durable removal.</summary>
        async Task<OutgoingMessages> RemoveMadeBlobsAsync()
        {
            var left = new List<BlobId>();
            foreach (var id in made)
            {
                try
                {
                    await blobs.RemoveAsync(householdId, id, CancellationToken.None);
                }
                catch (Exception)
                {
                    left.Add(id);
                }
            }

            made.Clear();
            return left.Count == 0 ? [] : [new RemovePhotoBlobs(command.Caller, left)];
        }
    }

    private static async Task<(ImportImage? Image, ImportImageFailure? Failure)> CopyImageAsync(
        string imageUrl,
        Uri pageUrl,
        IPageFetcher fetcher,
        IImageProcessor images,
        HouseholdFiles blobs,
        Guid householdId,
        List<BlobId> made,
        CancellationToken cancellationToken
    )
    {
        if (ImportImageRules.ResolveAddress(imageUrl, pageUrl) is not { } address)
            return (null, ImportImageFailure.NotAnAddress);

        var fetched = await fetcher.FetchImageAsync(address, cancellationToken);
        if (fetched.IsFailed)
            return (null, ImportImageRules.ToImageFailure(fetched.Failure.Value));

        return await KeepImageAsync(
            fetched.Image.Content,
            ImportImageRules.MinEdge,
            images,
            blobs,
            householdId,
            made,
            cancellationToken
        );
    }

    private static async Task<(
        ImportImage? Image,
        ImportImageFailure? Failure
    )> KeepPaprikaPhotoAsync(
        IPaprikaRecipeReader paprika,
        ImportSnapshot snapshot,
        IImageProcessor images,
        HouseholdFiles blobs,
        Guid householdId,
        List<BlobId> made,
        CancellationToken cancellationToken
    )
    {
        var file = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException(
                "The file of the import is missing from the blob store."
            );
        if (
            ImportSnapshotReading.ReadPaprikaRecipe(paprika, file, snapshot)?.Photo is not { } photo
        )
            return (null, ImportImageFailure.NotAnImage);
        if (photo.LongLength > RecipePhotoRules.MaxBytes)
            return (null, ImportImageFailure.TooLarge);

        return await KeepImageAsync(photo, 0, images, blobs, householdId, made, cancellationToken);
    }

    private static async Task<(ImportImage? Image, ImportImageFailure? Failure)> KeepImageAsync(
        byte[] content,
        int minEdge,
        IImageProcessor images,
        HouseholdFiles blobs,
        Guid householdId,
        List<BlobId> made,
        CancellationToken cancellationToken
    )
    {
        var (facts, unusable) = ImportPictureReading.ReadUsablePicture(images, content, minEdge);
        if (facts is null)
            return (null, unusable);

        var written = await images.WriteVariantsAsync(
            content,
            [
                new ImageVariantRequest(
                    ImageVariantFormat.WebP,
                    ImportImageRules.PreviewEdge,
                    ImportImageRules.PreviewQuality
                ),
            ],
            cancellationToken
        );
        if (written.IsRefused)
            return (null, ImportPictureReading.ToImportImageFailure(written.Refusal.Value));

        var original = await blobs.StoreAsync(
            householdId,
            new Blob(content, RecipePhotoRules.GetContentType(facts.Format)),
            BlobKind.Import,
            cancellationToken
        );
        made.Add(original);
        var small = await blobs.StoreAsync(
            householdId,
            new Blob(written.Value[0].Content, ImportImageRules.PreviewContentType),
            BlobKind.Import,
            cancellationToken
        );
        made.Add(small);
        return (
            ImportImage.Kept(
                original,
                small,
                facts.Format,
                facts.DisplayWidth,
                facts.DisplayHeight
            ),
            null
        );
    }

    public static async Task<Result<Blob>> Handle(
        GetImportImage query,
        IImportRepository imports,
        HouseholdFiles blobs,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, query.ImportId, cancellationToken)
            is not { } import
        )
            return Result.Fail<Blob>(new NoSuchImport());

        return
            import.Image is { State: ImportImageState.Kept, Preview: { } preview }
            && await blobs.ReadAsync(householdId, preview, cancellationToken) is { } blob
            ? Result.Ok(blob)
            : Result.Fail<Blob>(new NoSuchImportImage());
    }

    public static async Task<Result<Blob>> Handle(
        GetImportSourcePicture query,
        IImportRepository imports,
        HouseholdFiles blobs,
        IDocumentPictureReader pictures,
        IImageProcessor images,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, query.ImportId, cancellationToken)
            is not { } import
        )
            return Result.Fail<Blob>(new NoSuchImport());

        var sources = await ImportSourcePictures.ListAsync(
            householdId,
            import,
            blobs,
            pictures,
            cancellationToken
        );
        return
            query.Index >= 0
            && query.Index < sources.Count
            && await sources[query.Index]() is { } original
            && await ImportScanReading.RenderUprightJpegAsync(original, images, cancellationToken)
                is { } jpeg
            ? Result.Ok(new Blob(jpeg, ImportFileTypes.JpegContentType))
            : Result.Fail<Blob>(new NoSuchImportSourcePicture());
    }
}
