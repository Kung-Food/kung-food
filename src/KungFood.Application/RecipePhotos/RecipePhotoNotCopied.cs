using FluentResults;
using KungFood.Domain.Imports;

namespace KungFood.Application.RecipePhotos;

public sealed class RecipePhotoNotCopied(ImportImageFailure reason)
    : Error("the picture was not copied")
{
    public ImportImageFailure Reason { get; } = reason;
}
