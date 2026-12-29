using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Storage;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Wolverine;

namespace KungFood.Interactors.RecipePhotos;

/// <summary>Stores a picture as the photo of a recipe.</summary>
internal static class RecipePhotoStoring
{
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
    internal static async Task<(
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

    internal static Error ToError(ImageRefusal refusal) =>
        refusal switch
        {
            ImageRefusal.TooLarge => new RecipePhotoTooLarge(),
            ImageRefusal.Unsupported => new RecipePhotoInvalid(RecipePhotoReason.Unsupported),
            _ => new RecipePhotoInvalid(RecipePhotoReason.NotAnImage),
        };
}
