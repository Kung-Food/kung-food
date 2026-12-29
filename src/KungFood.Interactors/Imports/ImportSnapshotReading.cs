using System.Text;
using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.Interactors.Imports;

/// <summary>Reads what a snapshot holds: Paprika recipes and the text of a document.</summary>
internal static class ImportSnapshotReading
{
    internal static bool IsPaprika(ImportSnapshot snapshot) =>
        snapshot.ContentType
            is ImportFileTypes.PaprikaContentType
                or ImportFileTypes.PaprikaEntryContentType;

    internal static PaprikaRecipe? ReadPaprikaRecipe(
        IPaprikaRecipeReader paprika,
        Blob blob,
        ImportSnapshot snapshot
    ) =>
        snapshot.ContentType == ImportFileTypes.PaprikaEntryContentType
            ? PaprikaRecipe.FromBytes(blob.Content)
        : paprika.Read(blob.Content, withPhotos: true) is { IsFailed: false, Recipes: [var only] }
            ? only
        : null;

    internal static DocumentTextOutcome ReadDocumentText(
        IDocumentTextReader documents,
        Blob file,
        ImportSnapshot snapshot
    ) =>
        snapshot.ContentType == "text/plain"
            ? DocumentTextOutcome.Read(Encoding.UTF8.GetString(file.Content))
        : ImportFileTypes.FindKind(snapshot.ContentType) is { } kind && !kind.IsPicture()
            ? documents.Read(file.Content, kind)
        : DocumentTextOutcome.Failed(ImportFailure.Unreadable);
}
