using KungFood.Domain.Households;

namespace KungFood.Application.RecipePhotos;

/// <summary>Copies a picture from the web into a recipe of the caller's household as its photo.</summary>
/// <param name="Address">The picture's address, or with <paramref name="IsPage"/> that of a recipe page whose photo is used.</param>
/// <param name="Confirm">True to replace a photo the recipe already has.</param>
public sealed record CopyRecipePhoto(
    Caller Caller,
    Guid RecipeId,
    string Address,
    bool IsPage,
    bool Confirm
) : IHouseholdScoped;
