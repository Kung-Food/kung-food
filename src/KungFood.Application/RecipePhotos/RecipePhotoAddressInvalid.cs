using FluentResults;

namespace KungFood.Application.RecipePhotos;

public sealed class RecipePhotoAddressInvalid()
    : Error("the address is missing, too long, or not an http or https address with no user-info");
