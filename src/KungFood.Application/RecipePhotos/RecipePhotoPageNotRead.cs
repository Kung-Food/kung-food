using FluentResults;
using KungFood.Domain.Imports;

namespace KungFood.Application.RecipePhotos;

/// <summary>A page did not give a photo address; <see cref="ImportFailure.NothingReadable"/> when it names none.</summary>
public sealed class RecipePhotoPageNotRead(ImportFailure reason)
    : Error("no photo address was read from the page")
{
    public ImportFailure Reason { get; } = reason;
}
