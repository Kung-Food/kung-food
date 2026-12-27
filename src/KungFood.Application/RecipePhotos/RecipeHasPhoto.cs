using FluentResults;

namespace KungFood.Application.RecipePhotos;

public sealed class RecipeHasPhoto()
    : Error("the recipe has a photo, and replacing it was not confirmed");
