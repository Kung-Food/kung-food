using System.Text;
using KungFood.Application.PublicCookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.PublicPages;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Export;
using KungFood.Repositories;

namespace KungFood.Interactors.PublicPages;

/// <summary>Makes what a public recipe page shows, for a recipe of a cookbook's page and for one read by its own link.</summary>
internal static class PublicRecipePages
{
    /// <summary>Strips the recipe to what may be shown and writes its JSON-LD. <paramref name="pagePath"/> is the recipe's own page, under which its photo is.</summary>
    public static async Task<PublicRecipePage> BuildPageAsync(
        Guid householdId,
        Recipe found,
        string? cookbookName,
        string pagePath,
        string origin,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var recipe = SharedRecipe.HidePrivateParts(
            found with
            {
                Photo = KeepIfReady(
                    await photos.FindAsync(householdId, found.Id, cancellationToken)
                ),
            }
        );
        var image = PublicPhotoRules.FindPreviewVariant(recipe.Photo);
        var jsonLd = RecipeJsonLd.Write(
            recipe,
            image is null
                ? null
                : origin + PublicPhotoRules.BuildPhotoPath(pagePath, recipe.Photo!, image),
            withKungFoodExtension: false
        );
        return new PublicRecipePage(cookbookName, recipe, Encoding.UTF8.GetString(jsonLd));
    }

    /// <summary>Keeps a photo a public page may show: one that is ready.</summary>
    public static RecipePhoto? KeepIfReady(RecipePhoto? photo) =>
        photo is { State: RecipePhotoState.Ready } ? photo : null;
}
