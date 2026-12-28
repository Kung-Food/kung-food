using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.PublicPages;
using KungFood.Domain.PublicRecipes;
using KungFood.Domain.RecipePhotos;

namespace KungFood.Specs.Rules.PublicRecipes;

public class PublicRecipeAddresses
{
    [Test]
    public async Task The_page_is_under_r_with_no_recipe_id_and_a_photo_is_under_the_page()
    {
        var token = PublicRecipeRules.GenerateToken();
        var variant = new PhotoVariant(
            640,
            640,
            480,
            PhotoVariantFormat.WebP,
            new BlobId(Guid.NewGuid()),
            1
        );
        var photo = new RecipePhoto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new BlobId(Guid.NewGuid()),
            ImageFormat.Jpeg,
            4000,
            3000,
            RecipePhotoState.Ready,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            Variants: [variant]
        );
        var page = PublicRecipeRules.BuildRecipePath(token);

        await Assert.That(PublicRecipeRules.IsToken(token)).IsTrue();
        await Assert.That(page).IsEqualTo($"/r/{token}");
        await Assert
            .That(PublicPhotoRules.BuildPhotoPath(page, photo, variant))
            .IsEqualTo($"/r/{token}/photo/640.webp?v={photo.Id:N}");
    }
}
