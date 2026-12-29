using System.Security.Cryptography;
using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.RecipePhotos;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Storage;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;

namespace KungFood.Interactors.Imports;

/// <summary>Shows imports to a member, who chooses among their recipes or discards them.</summary>
[WolverineHandler]
public static class ImportReviewHandlers
{
    public static async Task<Result<Import>> Handle(
        GetImport query,
        IImportRepository imports,
        HouseholdFiles blobs,
        IDocumentTextReader documents,
        IDocumentPictureReader pictures,
        IPaprikaRecipeReader paprika,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, query.ImportId, cancellationToken)
            is not { } import
        )
            return Result.Fail<Import>(new NoSuchImport());

        if (import.Draft?.Method == ExtractionSource.ImageRead)
        {
            var sources = await ImportSourcePictures.ListAsync(
                householdId,
                import,
                blobs,
                pictures,
                cancellationToken
            );
            return Result.Ok(import with { SourcePictures = sources.Count });
        }

        if (
            import
                is {
                    Kind: ImportSourceKind.File,
                    Status: ImportStatus.Drafted,
                    Snapshot: { } entrySnapshot
                }
            && ImportSnapshotReading.IsPaprika(entrySnapshot)
            && await blobs.ReadAsync(householdId, entrySnapshot.Blob, cancellationToken)
                is { } entryFile
            && ImportSnapshotReading.ReadPaprikaRecipe(paprika, entryFile, entrySnapshot)
                is { } entry
        )
            return Result.Ok(import with { Text = entry.BuildReadableText() });

        if (
            import
                is {
                    Kind: ImportSourceKind.Text,
                    Status: ImportStatus.Drafted,
                    Snapshot: { } snapshot
                }
            && await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken) is { } stored
        )
            return Result.Ok(import with { Text = Encoding.UTF8.GetString(stored.Content) });

        if (
            import
                is {
                    Kind: ImportSourceKind.File,
                    Status: ImportStatus.Drafted,
                    Snapshot: { } fileSnapshot
                }
            && await blobs.ReadAsync(householdId, fileSnapshot.Blob, cancellationToken) is { } file
            && ImportSnapshotReading.ReadDocumentText(documents, file, fileSnapshot)
                is { IsFailed: false } outcome
        )
            return Result.Ok(import with { Text = outcome.Text });

        if (import is { Status: ImportStatus.NeedsChoice, Snapshot: { } waiting })
        {
            var children = await imports.ListChildrenAsync(
                householdId,
                import.Id,
                cancellationToken
            );
            var (found, skipped) = await FindRecipesInSnapshotAsync(
                householdId,
                waiting,
                blobs,
                documents,
                paprika,
                withPhotos: false,
                cancellationToken
            );
            return Result.Ok(
                import with
                {
                    Found = found,
                    Skipped = skipped,
                    Children = [.. children.Where(IsStillChosen)],
                }
            );
        }

        return Result.Ok(import);
    }

    private static readonly TimeSpan AwaitPoll = TimeSpan.FromMilliseconds(500);

    public static async Task<Result<Import>> Handle(
        AwaitImport query,
        IImportRepository imports,
        HouseholdFiles blobs,
        IDocumentTextReader documents,
        IDocumentPictureReader pictures,
        IPaprikaRecipeReader paprika,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var started = clock.GetTimestamp();
        while (
            await imports.FindAsync(query.Caller.HouseholdId, query.ImportId, cancellationToken)
                is { Status: ImportStatus.Queued or ImportStatus.Fetched }
            && query.MaxWait - clock.GetElapsedTime(started) is var left
            && left > TimeSpan.Zero
        )
            await Task.Delay(left < AwaitPoll ? left : AwaitPoll, clock, cancellationToken);

        return await Handle(
            new GetImport(query.Caller, query.ImportId),
            imports,
            blobs,
            documents,
            pictures,
            paprika,
            cancellationToken
        );
    }

    private static bool IsStillChosen(Import child) =>
        child.Status is not (ImportStatus.Discarded or ImportStatus.RecipeDeleted);

    private static async Task<(
        IReadOnlyList<FoundRecipe>? Found,
        IReadOnlyList<SkippedEntry>? Skipped
    )> FindRecipesInSnapshotAsync(
        Guid householdId,
        ImportSnapshot snapshot,
        HouseholdFiles blobs,
        IDocumentTextReader documents,
        IPaprikaRecipeReader paprika,
        bool withPhotos,
        CancellationToken cancellationToken
    )
    {
        if (await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken) is not { } stored)
            return (null, null);
        if (ImportSnapshotReading.IsPaprika(snapshot))
            return paprika.Read(stored.Content, withPhotos) is { IsFailed: false } outcome
                ? ([.. outcome.Recipes.Select(PaprikaRecipes.ToFoundRecipe)], outcome.Skipped)
                : (null, null);

        return (
            ImportSnapshotReading.ReadDocumentText(documents, stored, snapshot)
                is { IsFailed: false } read
                ? RecipeSplitter.FindSeveral(read.Text)
                : null,
            null
        );
    }

    public static async Task<(Result<IReadOnlyList<Import>>, OutgoingMessages)> Handle(
        ChooseRecipes command,
        IImportRepository imports,
        HouseholdFiles blobs,
        IDocumentTextReader documents,
        IPaprikaRecipeReader paprika,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not { } parent
        )
            return (Result.Fail<IReadOnlyList<Import>>(new NoSuchImport()), []);
        if (parent is not { Status: ImportStatus.NeedsChoice, Snapshot: { } snapshot })
            return (Result.Fail<IReadOnlyList<Import>>(new ImportHasNoChoice()), []);
        if (
            command.Whole
                ? command.Indexes.Count != 0 || ImportSnapshotReading.IsPaprika(snapshot)
                : command.Indexes.Count == 0
                    || command.Indexes.Distinct().Count() != command.Indexes.Count
        )
            return (Result.Fail<IReadOnlyList<Import>>(new ImportChoiceInvalid()), []);

        var (read, _) = await FindRecipesInSnapshotAsync(
            householdId,
            snapshot,
            blobs,
            documents,
            paprika,
            withPhotos: true,
            cancellationToken
        );
        var found = read
            ?? throw new InvalidOperationException(
                $"The text of import {parent.Id} could not be read again."
            );
        if (!command.Whole && command.Indexes.Any(index => index < 0 || index >= found.Count))
            return (Result.Fail<IReadOnlyList<Import>>(new ImportChoiceInvalid()), []);

        var wanted = command.Whole
            ?
            [
                await BuildWholeRecipeAsync(
                    parent,
                    householdId,
                    snapshot,
                    blobs,
                    documents,
                    cancellationToken
                ),
            ]
            : command.Indexes.Select(index => found[index]).ToList();

        var existing = (await imports.ListChildrenAsync(householdId, parent.Id, cancellationToken))
            .Where(IsStillChosen)
            .ToDictionary(child => child.PartIndex!.Value);
        var answered = new List<Import>();
        var messages = new OutgoingMessages();
        foreach (var recipe in wanted)
        {
            if (existing.TryGetValue(recipe.Index, out var child))
            {
                if (child.Status == ImportStatus.Fetched)
                    messages.Add(new BuildImportDraft(command.Caller, child.Id));
            }
            else
            {
                child = await AddChildAsync(
                    command.Caller,
                    parent,
                    recipe,
                    imports,
                    blobs,
                    clock,
                    cancellationToken
                );
                messages.Add(new BuildImportDraft(command.Caller, child.Id));
            }
            answered.Add(child);
        }
        return (Result.Ok<IReadOnlyList<Import>>(answered), messages);
    }

    private static async Task<FoundRecipe> BuildWholeRecipeAsync(
        Import parent,
        Guid householdId,
        ImportSnapshot snapshot,
        HouseholdFiles blobs,
        IDocumentTextReader documents,
        CancellationToken cancellationToken
    )
    {
        var stored = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException($"The text of import {parent.Id} is gone.");
        var text = ImportSnapshotReading.ReadDocumentText(documents, stored, snapshot).Text ?? "";
        const string suffix = ", as one recipe";
        var name = parent.DisplayName;
        var room = ImportRules.FileNameMaxLength - suffix.Length;
        var title = (name.Length > room ? name[..room] : name) + suffix;
        return new FoundRecipe(ImportRules.WholeIndex, title, 0, 0, [], text);
    }

    private static async Task<Import> AddChildAsync(
        Caller caller,
        Import parent,
        FoundRecipe recipe,
        IImportRepository imports,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = caller.HouseholdId;
        var bytes = Encoding.UTF8.GetBytes(recipe.Text);
        var now = clock.GetUtcNow();
        var ofPaprika = parent.Snapshot is { } held && ImportSnapshotReading.IsPaprika(held);
        var contentType = ofPaprika ? ImportFileTypes.PaprikaEntryContentType : "text/plain";
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(bytes, $"{contentType}; charset=utf-8"),
            BlobKind.Import,
            cancellationToken
        );
        var child = new Import(
            Guid.CreateVersion7(),
            null,
            ImportStatus.Fetched,
            caller.AccountId,
            now,
            null,
            new ImportSnapshot(
                blob,
                ofPaprika && PaprikaRecipe.FromBytes(bytes) is { } entry
                    ? PaprikaRecipes.ParseSourceUrl(entry)
                    : null,
                now,
                Convert.ToHexStringLower(SHA256.HashData(bytes)),
                contentType,
                bytes.LongLength,
                "utf-8"
            ),
            Kind: parent.Kind,
            FileName: parent.FileName,
            DriveFileId: parent.DriveFileId,
            ParentId: parent.Id,
            PartIndex: recipe.Index,
            PartTitle: recipe.Title
        );
        try
        {
            await imports.AddAsync(householdId, child, cancellationToken);
        }
        catch
        {
            await blobs.RemoveAsync(householdId, blob, CancellationToken.None);
            throw;
        }
        return child;
    }

    public static Task<IReadOnlyList<Import>> Handle(
        ListImports query,
        IImportRepository imports,
        CancellationToken cancellationToken
    ) =>
        imports.ListOpenAsync(
            query.Caller.HouseholdId,
            ImportRules.QueueMaxItems,
            cancellationToken
        );

    public static async Task<(Result, OutgoingMessages)> Handle(
        DiscardImport command,
        IImportRepository imports,
        HouseholdFiles blobs,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not { } import
        )
            return (Result.Fail(new NoSuchImport()), []);
        if (import.Status == ImportStatus.Saved)
            return (Result.Fail(new ImportAlreadySaved()), []);
        if (
            import.Status
                is not (ImportStatus.NeedsChoice or ImportStatus.Drafted or ImportStatus.Failed)
            || !await imports.MarkDiscardedAsync(householdId, import.Id, cancellationToken)
        )
            return (Result.Fail(new ImportNotDiscardable()), []);

        var image = await imports.TakeImageAsync(householdId, import.Id, cancellationToken);
        if (import.Snapshot is { } snapshot)
        {
            try
            {
                await blobs.RemoveAsync(householdId, snapshot.Blob, cancellationToken);
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                logs.CreateLogger("KungFood.Imports")
                    .LogError(
                        failure,
                        "The snapshot {Blob} of import {ImportId} was not removed after it was discarded.",
                        snapshot.Blob.Value,
                        import.Id
                    );
            }
        }

        return (
            Result.Ok(),
            image is { Blobs.Count: > 0 } ? [new RemovePhotoBlobs(command.Caller, image.Blobs)] : []
        );
    }
}
