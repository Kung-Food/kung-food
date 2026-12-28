using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Application.Storage;
using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Storage;
using KungFood.Interactors.Imports;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;
using Wolverine.Runtime.Handlers;

namespace KungFood.Interactors.RecipePhotos;

[WolverineHandler]
public static class RecipePhotosHandlers
{
    private static readonly PhotoVariantFormat[] Formats =
    [
        PhotoVariantFormat.Avif,
        PhotoVariantFormat.WebP,
    ];

    /// <summary>Raises the time limit of photo processing above the handler's own budget.</summary>
    public static void Configure(HandlerChain chain)
    {
        if (chain.MessageType == typeof(MakePhotoVariants))
            chain.ExecutionTimeoutInSeconds = (int)
                (RecipePhotoRules.VariantsBudget + TimeSpan.FromMinutes(1)).TotalSeconds;
    }

    public static async Task<(Result<RecipePhoto>, OutgoingMessages)> Handle(
        AddRecipePhoto command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IImageProcessor images,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        TimeProvider clock,
        CancellationToken cancellationToken
    ) =>
        await quotas.IsReachedAsync(command.Caller.HouseholdId, cancellationToken)
            ? (Result.Fail<RecipePhoto>(new StorageQuotaReached()), [])
            : await AddAsync(command, recipes, photos, images, blobs, clock, cancellationToken);

    /// <summary>Adds the photo without asking the storage quota: an archive restore that has started runs to the end.</summary>
    internal static async Task<(Result<RecipePhoto>, OutgoingMessages)> AddAsync(
        AddRecipePhoto command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IImageProcessor images,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var (stored, messages) = await StoreAsync(
            command,
            mayReplace: true,
            recipes,
            photos,
            images,
            blobs,
            clock,
            cancellationToken
        );
        return (stored.Map(s => s.Photo), messages);
    }

    /// <summary>Stores the original and keeps the photo; without <paramref name="mayReplace"/> only when the recipe has none.</summary>
    private static async Task<(
        Result<(RecipePhoto Photo, RecipePhoto? Replaced)>,
        OutgoingMessages
    )> StoreAsync(
        AddRecipePhoto command,
        bool mayReplace,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IImageProcessor images,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, command.RecipeId, cancellationToken))
            return Refuse(new NoSuchRecipe());
        if (command.Content.Length == 0)
            return Refuse(new RecipePhotoInvalid(RecipePhotoReason.Empty));
        if (command.Content.LongLength > RecipePhotoRules.MaxBytes)
            return Refuse(new RecipePhotoTooLarge());

        var read = images.ReadFacts(command.Content);
        if (read.IsRefused)
            return Refuse(ToError(read.Refusal.Value));

        var facts = read.Value;
        if (!RecipePhotoRules.IsAcceptedFormat(facts.Format))
            return Refuse(new RecipePhotoInvalid(RecipePhotoReason.Unsupported));

        var original = await blobs.StoreAsync(
            householdId,
            new Blob(command.Content, RecipePhotoRules.GetContentType(facts.Format)),
            BlobKind.Photo,
            cancellationToken
        );
        var photo = new RecipePhoto(
            Guid.CreateVersion7(),
            command.RecipeId,
            original,
            facts.Format,
            facts.DisplayWidth,
            facts.DisplayHeight,
            RecipePhotoState.Processing,
            command.Caller.AccountId,
            clock.GetUtcNow()
        );

        RecipePhoto? replaced = null;
        try
        {
            if (mayReplace)
                replaced = await photos.ReplaceAsync(householdId, photo, cancellationToken);
            else if (!await photos.AddAsync(householdId, photo, cancellationToken))
                return Refuse(
                    new RecipeHasPhoto(),
                    new RemovePhotoBlobs(command.Caller, [original])
                );
        }
        catch
        {
            await blobs.RemoveAsync(householdId, original, CancellationToken.None);
            throw;
        }

        OutgoingMessages messages =
        [
            new MakePhotoVariants(command.Caller, command.RecipeId, photo.Id),
        ];
        if (replaced is not null)
            messages.Add(new RemovePhotoBlobs(command.Caller, replaced.Blobs));
        return (Result.Ok((photo, replaced)), messages);

        static (Result<(RecipePhoto Photo, RecipePhoto? Replaced)>, OutgoingMessages) Refuse(
            Error error,
            params object[] messages
        ) => (Result.Fail<(RecipePhoto Photo, RecipePhoto? Replaced)>(error), [.. messages]);
    }

    public static async Task<(Result<RecipePhotoCopied>, OutgoingMessages)> Handle(
        CopyRecipePhoto command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IPageFetcher fetcher,
        IRecipePageReader reader,
        IImageProcessor images,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await recipes.FindAsync(householdId, command.RecipeId, cancellationToken)
            is not { } recipe
        )
            return Refuse(new NoSuchRecipe());
        if (ImportRules.ParseSource(command.Address) is not { } address)
            return Refuse(new RecipePhotoAddressInvalid());
        if (
            !command.Confirm
            && await photos.FindAsync(householdId, command.RecipeId, cancellationToken) is not null
        )
            return Refuse(new RecipeHasPhoto());
        if (await quotas.IsReachedAsync(householdId, cancellationToken))
            return Refuse(new StorageQuotaReached());

        if (command.IsPage)
        {
            var page = await fetcher.FetchAsync(address, cancellationToken);
            if (page.IsFailed)
                return Refuse(new RecipePhotoPageNotRead(page.Failure.Value));

            var html = PageText.Decode(page.Page.Content, page.Page.Charset);
            if (reader.Read(html, page.Page.FinalUrl)?.ImageUrl is not { } named)
                return Refuse(new RecipePhotoPageNotRead(ImportFailure.NothingReadable));
            if (ImportImageRules.ResolveAddress(named, page.Page.FinalUrl) is not { } resolved)
                return Refuse(new RecipePhotoNotCopied(ImportImageFailure.NotAnAddress));
            address = resolved;
        }

        var fetched = await fetcher.FetchImageAsync(address, cancellationToken);
        if (fetched.IsFailed)
            return Refuse(
                new RecipePhotoNotCopied(ImportImageRules.ToImageFailure(fetched.Failure.Value))
            );

        var picture = ImportsHandlers.ReadUsablePicture(
            images,
            fetched.Image.Content,
            ImportImageRules.MinEdge
        );
        if (picture.Failure is { } unusable)
            return Refuse(new RecipePhotoNotCopied(unusable));

        var decoded = images.ReadPreview(
            fetched.Image.Content,
            RecipePhotoRules.PreviewEdge,
            cancellationToken
        );
        if (decoded.IsRefused)
            return Refuse(
                new RecipePhotoNotCopied(
                    ImportsHandlers.ToImportImageFailure(decoded.Refusal.Value)
                )
            );

        var (stored, messages) = await StoreAsync(
            new AddRecipePhoto(command.Caller, command.RecipeId, fetched.Image.Content),
            mayReplace: command.Confirm,
            recipes,
            photos,
            images,
            blobs,
            clock,
            cancellationToken
        );
        return (
            stored.Map(s => new RecipePhotoCopied(
                recipe.Id,
                recipe.Title,
                s.Replaced is not null,
                fetched.Image.FinalUrl
            )),
            messages
        );

        static (Result<RecipePhotoCopied>, OutgoingMessages) Refuse(Error error) =>
            (Result.Fail<RecipePhotoCopied>(error), []);
    }

    public static async Task<(Result, OutgoingMessages)> Handle(
        RemoveRecipePhoto command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, command.RecipeId, cancellationToken))
            return (Result.Fail(new NoSuchRecipe()), []);

        return
            await photos.RemoveAsync(householdId, command.RecipeId, cancellationToken)
                is { } removed
            ? (Result.Ok(), [new RemovePhotoBlobs(command.Caller, removed.Blobs)])
            : (Result.Fail(new NoSuchRecipePhoto()), []);
    }

    public static async Task<Result<Blob>> Handle(
        GetRecipePhotoImage query,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        HouseholdFiles blobs,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, query.RecipeId, cancellationToken))
            return Result.Fail<Blob>(new NoSuchRecipe());
        return await RecipePhotoImages.ReadAsync(
            householdId,
            query.RecipeId,
            query.Variant,
            photos,
            blobs,
            cancellationToken
        );
    }

    public static async Task<OutgoingMessages> Handle(
        MakePhotoVariants command,
        IRecipePhotoRepository photos,
        IImageProcessor images,
        HouseholdFiles blobs,
        ILoggerFactory logs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await photos.FindAsync(householdId, command.RecipeId, cancellationToken)
                is not { State: RecipePhotoState.Processing } photo
            || photo.Id != command.PhotoId
        )
            return [];

        using var budget = new CancellationTokenSource(RecipePhotoRules.VariantsBudget, clock);
        using var allowed = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            budget.Token
        );
        var made = new List<BlobId>();
        try
        {
            var original = await blobs.ReadAsync(householdId, photo.Original, allowed.Token);
            if (original is null)
                return await FailAsync(RecipePhotoFailure.Unavailable);

            var preview = images.ReadPreview(
                original.Content,
                RecipePhotoRules.PreviewEdge,
                allowed.Token
            );
            if (preview.IsRefused)
                return await FailAsync(ToPhotoFailure(preview.Refusal.Value));

            var planned = RecipePhotoRules
                .ChooseEdges(Math.Max(photo.Width, photo.Height))
                .SelectMany(edge => Formats.Select(format => (Edge: edge, Format: format)))
                .ToArray();
            var written = await images.WriteVariantsAsync(
                original.Content,
                [
                    .. planned.Select(p => new ImageVariantRequest(
                        p.Format == PhotoVariantFormat.Avif
                            ? ImageVariantFormat.Avif
                            : ImageVariantFormat.WebP,
                        p.Edge,
                        p.Format == PhotoVariantFormat.Avif
                            ? RecipePhotoRules.AvifQuality
                            : RecipePhotoRules.WebPQuality
                    )),
                ],
                allowed.Token
            );
            if (written.IsRefused)
                return await FailAsync(ToPhotoFailure(written.Refusal.Value));

            var variants = new List<PhotoVariant>();
            foreach (var ((edge, format), image) in planned.Zip(written.Value))
            {
                var id = await blobs.StoreAsync(
                    householdId,
                    new Blob(image.Content, PhotoVariantName.GetContentType(format)),
                    BlobKind.Photo,
                    allowed.Token
                );
                made.Add(id);
                variants.Add(
                    new PhotoVariant(
                        edge,
                        image.Facts.Width,
                        image.Facts.Height,
                        format,
                        id,
                        image.Content.LongLength
                    )
                );
            }

            if (
                await photos.MarkReadyAsync(
                    householdId,
                    photo.Id,
                    Blurhash.EncodeAutoComponents(preview.Value),
                    variants,
                    allowed.Token
                )
            )
                return [];

            return await RemoveMadeBlobsAsync();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await RemoveMadeBlobsAsync();
            throw;
        }
        catch (OperationCanceledException) when (budget.IsCancellationRequested)
        {
            logs.CreateLogger("KungFood.RecipePhotos")
                .LogWarning(
                    "The variants of photo {PhotoId} of recipe {RecipeId} were not made within {Budget}.",
                    photo.Id,
                    photo.RecipeId,
                    RecipePhotoRules.VariantsBudget
                );
            return await FailAsync(RecipePhotoFailure.Unavailable);
        }
        catch (Exception failure)
        {
            logs.CreateLogger("KungFood.RecipePhotos")
                .LogError(
                    failure,
                    "The variants of photo {PhotoId} of recipe {RecipeId} could not be made.",
                    photo.Id,
                    photo.RecipeId
                );
            return await FailAsync(RecipePhotoFailure.Unavailable);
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

        async Task<OutgoingMessages> FailAsync(RecipePhotoFailure reason)
        {
            var messages = await RemoveMadeBlobsAsync();
            await photos.MarkFailedAsync(householdId, photo.Id, reason, cancellationToken);
            return messages;
        }
    }

    public static async Task Handle(
        RemovePhotoBlobs command,
        HouseholdFiles blobs,
        ILoggerFactory logs
    )
    {
        Exception? failed = null;
        foreach (var id in command.Blobs)
        {
            try
            {
                await blobs.RemoveAsync(command.Caller.HouseholdId, id);
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                failed = failure;
                logs.CreateLogger("KungFood.RecipePhotos")
                    .LogError(
                        failure,
                        "The blob {Blob} of a removed photo was not removed.",
                        id.Value
                    );
            }
        }

        if (failed is not null)
            throw new IOException("Some blobs of a removed photo were not removed.", failed);
    }

    private static RecipePhotoFailure ToPhotoFailure(ImageRefusal refusal) =>
        refusal switch
        {
            ImageRefusal.Unsupported => RecipePhotoFailure.Unsupported,
            ImageRefusal.TooLarge => RecipePhotoFailure.TooLarge,
            _ => RecipePhotoFailure.Damaged,
        };

    private static Error ToError(ImageRefusal refusal) =>
        refusal switch
        {
            ImageRefusal.TooLarge => new RecipePhotoTooLarge(),
            ImageRefusal.Unsupported => new RecipePhotoInvalid(RecipePhotoReason.Unsupported),
            _ => new RecipePhotoInvalid(RecipePhotoReason.NotAnImage),
        };
}
