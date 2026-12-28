using KungFood.Domain.RecipePhotos;

namespace KungFood.Domain.PublicPages;

/// <summary>What a public page shows of a photo and where it is.</summary>
public static class PublicPhotoRules
{
    /// <summary>The longest edge of the picture a link preview is given.</summary>
    public const int PreviewEdgeMax = 1280;

    /// <summary>The address of a variant under the recipe's own page. The photo's id only varies the address, so a replaced photo is not taken from a cache.</summary>
    public static string BuildPhotoPath(string pagePath, RecipePhoto photo, PhotoVariant variant) =>
        $"{pagePath}/photo/{variant.Name}?v={photo.Id:N}";

    /// <summary>The WebP variant with the largest edge of at most <see cref="PreviewEdgeMax"/>, or the smallest there is. Null with no WebP variant.</summary>
    public static PhotoVariant? FindPreviewVariant(RecipePhoto? photo)
    {
        var webp = photo?.Variants.Where(v => v.Format == PhotoVariantFormat.WebP).ToList();
        if (webp is not { Count: > 0 })
            return null;

        return webp.Where(v => v.Edge <= PreviewEdgeMax).MaxBy(v => v.Edge)
            ?? webp.MinBy(v => v.Edge);
    }
}
