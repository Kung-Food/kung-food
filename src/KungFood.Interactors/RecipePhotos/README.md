# RecipePhotos

A recipe's one photo. Decisions: [ADR 0033](../../../doc/decisions/0033-recipe-photos.md), [ADR 0036](../../../doc/decisions/0036-photo-saved-with-the-recipe.md), [ADR 0217](../../../doc/decisions/0217-mcp-sets-a-recipes-photo.md).

## Rules

1. `RecipePhotosHandlers` keeps the record in `IRecipePhotoRepository` (`RecipePhotos`, one row per recipe, cascade from the recipe) and the original and variants in the blob store. The photo is beside the recipe, outside its versions.
2. `AddRecipePhoto` stores the original, replaces the record and publishes `MakePhotoVariants` (durable) and, for a replaced photo, `RemovePhotoBlobs`.
3. `MakePhotoVariants` makes AVIF and WebP at each planned width and the blurhash, then marks the photo Ready or Failed. It does nothing unless the photo is still processing and is the photo it names, so a retry is safe.
4. One attempt may take `RecipePhotoRules.VariantsBudget`; past it the photo is failed. `Configure` raises Wolverine's 60-second handler limit above the budget for this message, so the limit never ends the work first.
5. `RemovePhotoBlobs` retries until the store has removed every blob. Removing, replacing and deleting a recipe publish it.
6. `RecipeHandlers` puts the photo on a recipe and its list item.
7. `CopyRecipePhoto` copies a picture from the web and ends in the same step as `AddRecipePhoto`. It refuses to replace a photo without `Confirm`, asked before anything is fetched and again as the photo is kept (`IRecipePhotoRepository.AddAsync`, with the recipe's row locked, so of several at once one is kept), and refuses a full quota before fetching. The picture is judged as an import judges a page's (`ImportPictureReading.ReadUsablePicture`) and decoded once first, so a damaged one never replaces a good photo.

## Where things are

Messages: `AddRecipePhoto`, `CopyRecipePhoto`, `RemoveRecipePhoto`, `GetRecipePhotoImage`, `MakePhotoVariants`, `RemovePhotoBlobs`. `RecipePhotosController` serves `GET .../photo/{variant}` under the household policy with a private, immutable cache header.
