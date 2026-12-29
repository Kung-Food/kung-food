using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Repositories;

namespace KungFood.Interactors.Imports;

/// <summary>Reads whether a picture can be a recipe's photo.</summary>
internal static class ImportPictureReading
{
    /// <summary>Reads a picture's facts, or why it cannot be a recipe's photo.</summary>
    internal static (ImageFacts? Facts, ImportImageFailure? Failure) ReadUsablePicture(
        IImageProcessor images,
        byte[] content,
        int minEdge
    )
    {
        var read = images.ReadFacts(content);
        if (read.IsRefused)
            return (null, ToImportImageFailure(read.Refusal.Value));

        var facts = read.Value;
        if (!RecipePhotoRules.IsAcceptedFormat(facts.Format))
            return (null, ImportImageFailure.Unsupported);
        if (Math.Max(facts.DisplayWidth, facts.DisplayHeight) < minEdge)
            return (null, ImportImageFailure.TooSmall);
        return (facts, null);
    }

    internal static ImportImageFailure ToImportImageFailure(ImageRefusal refusal) =>
        refusal switch
        {
            ImageRefusal.Unsupported => ImportImageFailure.Unsupported,
            ImageRefusal.TooLarge => ImportImageFailure.TooLarge,
            _ => ImportImageFailure.NotAnImage,
        };
}
