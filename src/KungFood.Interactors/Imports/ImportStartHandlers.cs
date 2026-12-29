using System.Security.Cryptography;
using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Storage;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Storage;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Wolverine;
using Wolverine.Attributes;

namespace KungFood.Interactors.Imports;

/// <summary>Starts an import from an address, text, a file, Google Drive or a page the browser read.</summary>
[WolverineHandler]
public static class ImportStartHandlers
{
    public static async Task<(Result<Import>, OutgoingMessages)> Handle(
        StartImport command,
        IImportRepository imports,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (command.Text is not null)
            return await StartTextAsync(command, imports, blobs, clock, cancellationToken);

        if (ImportRules.ParseSource(command.Url) is not { } url)
            return (Result.Fail<Import>(new ImportUrlInvalid()), []);

        var import = new Import(
            Guid.CreateVersion7(),
            url,
            ImportStatus.Queued,
            command.Caller.AccountId,
            clock.GetUtcNow(),
            null,
            null
        );
        await imports.AddAsync(command.Caller.HouseholdId, import, cancellationToken);
        return (Result.Ok(import), [new FetchImport(command.Caller, import.Id)]);
    }

    private static async Task<(Result<Import>, OutgoingMessages)> StartTextAsync(
        StartImport command,
        IImportRepository imports,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(command.Url))
            return (Result.Fail<Import>(new ImportSourceAmbiguous()), []);
        if (ImportRules.ParseText(command.Text) is not { } text)
            return (Result.Fail<Import>(new ImportTextInvalid()), []);

        var householdId = command.Caller.HouseholdId;
        var bytes = Encoding.UTF8.GetBytes(text);
        var now = clock.GetUtcNow();
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(bytes, "text/plain; charset=utf-8"),
            BlobKind.Import,
            cancellationToken
        );
        var several = RecipeSplitter.FindSeveral(text).Count;
        var import = new Import(
            Guid.CreateVersion7(),
            null,
            several switch
            {
                0 => ImportStatus.Fetched,
                <= ImportRules.MaxFoundRecipes => ImportStatus.NeedsChoice,
                _ => ImportStatus.Failed,
            },
            command.Caller.AccountId,
            now,
            several > ImportRules.MaxFoundRecipes ? ImportFailure.TooManyRecipes : null,
            new ImportSnapshot(
                blob,
                null,
                now,
                Convert.ToHexStringLower(SHA256.HashData(bytes)),
                "text/plain",
                bytes.LongLength,
                "utf-8"
            ),
            Kind: ImportSourceKind.Text,
            FoundCount: several is > 0 and <= ImportRules.MaxFoundRecipes ? several : null
        );
        try
        {
            await imports.AddAsync(householdId, import, cancellationToken);
        }
        catch
        {
            await blobs.RemoveAsync(householdId, blob, CancellationToken.None);
            throw;
        }
        return (
            Result.Ok(import),
            import.Status == ImportStatus.Fetched
                ? [new BuildImportDraft(command.Caller, import.Id)]
                : []
        );
    }

    public static Task<(Result<Import>, OutgoingMessages)> Handle(
        StartFileImport command,
        IImportRepository imports,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        TimeProvider clock,
        CancellationToken cancellationToken
    ) =>
        StartFileAsync(
            command.Caller,
            command.FileName,
            command.Content,
            null,
            imports,
            blobs,
            quotas,
            clock,
            cancellationToken
        );

    public static async Task<(Result<Import>, OutgoingMessages)> Handle(
        StartDriveImport command,
        IDriveFileReader drive,
        IImportRepository imports,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var read = await drive.ReadAsync(
            command.AccessToken,
            command.FileId,
            PaprikaRules.FileMaxBytes,
            cancellationToken
        );
        if (read.IsFailed)
            return (
                Result.Fail<Import>(
                    read.Failure switch
                    {
                        DriveFailure.AccessExpired => new DriveAccessExpired(),
                        DriveFailure.NotFound => new DriveFileUnavailable(),
                        DriveFailure.NotSupported => new ImportFileInvalid(
                            ImportFileReason.NotSupported
                        ),
                        DriveFailure.TooLarge => new ImportFileTooLarge(),
                        _ => new DriveUnavailable(),
                    }
                ),
                []
            );

        return await StartFileAsync(
            command.Caller,
            read.File.Name,
            read.File.Content,
            command.FileId,
            imports,
            blobs,
            quotas,
            clock,
            cancellationToken
        );
    }

    private static async Task<(Result<Import>, OutgoingMessages)> StartFileAsync(
        Caller caller,
        string? fileName,
        byte[] content,
        string? driveFileId,
        IImportRepository imports,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (content.Length == 0)
            return (Result.Fail<Import>(new ImportFileInvalid(ImportFileReason.Empty)), []);
        if (content.LongLength > PaprikaRules.FileMaxBytes)
            return (Result.Fail<Import>(new ImportFileTooLarge()), []);
        var detected = ImportFileTypes.Detect(content);
        if (content.LongLength > ImportRules.FileMaxBytes && detected != ImportFileKind.Paprika)
            return (Result.Fail<Import>(new ImportFileTooLarge()), []);
        if (detected is not { } kind)
            return (
                Result.Fail<Import>(
                    new ImportFileInvalid(
                        ImportFileTypes.IsLegacyOffice(content)
                            ? ImportFileReason.LegacyWord
                            : ImportFileReason.NotSupported
                    )
                ),
                []
            );

        var householdId = caller.HouseholdId;
        if (await quotas.IsReachedAsync(householdId, cancellationToken))
            return (Result.Fail<Import>(new StorageQuotaReached()), []);

        var now = clock.GetUtcNow();
        var contentType = ImportFileTypes.GetContentType(kind);
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(content, contentType),
            BlobKind.Import,
            cancellationToken
        );
        var import = new Import(
            Guid.CreateVersion7(),
            null,
            ImportStatus.Queued,
            caller.AccountId,
            now,
            null,
            new ImportSnapshot(
                blob,
                null,
                now,
                Convert.ToHexStringLower(SHA256.HashData(content)),
                contentType,
                content.LongLength
            ),
            Kind: ImportSourceKind.File,
            FileName: ImportFileTypes.CleanName(fileName, kind),
            DriveFileId: driveFileId
        );
        try
        {
            await imports.AddAsync(householdId, import, cancellationToken);
        }
        catch
        {
            await blobs.RemoveAsync(householdId, blob, CancellationToken.None);
            throw;
        }
        return (Result.Ok(import), [new FetchImport(caller, import.Id)]);
    }

    public static async Task<(Result<Import>, OutgoingMessages)> Handle(
        StartPageImport command,
        IImportRepository imports,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (ImportRules.ParseSource(command.Url) is not { } parsed)
            return (Result.Fail<Import>(new ImportUrlInvalid()), []);
        if (command.Html.LongLength > ImportRules.PageMaxBytes)
            return (Result.Fail<Import>(new ImportPageTooLarge()), []);
        if (string.IsNullOrWhiteSpace(Encoding.UTF8.GetString(command.Html)))
            return (Result.Fail<Import>(new ImportPageInvalid()), []);

        var address = new Uri(parsed.GetLeftPart(UriPartial.Query));
        var householdId = command.Caller.HouseholdId;
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(command.Html, "text/html; charset=utf-8"),
            BlobKind.Import,
            cancellationToken
        );
        var now = clock.GetUtcNow();
        var import = new Import(
            Guid.CreateVersion7(),
            address,
            ImportStatus.Fetched,
            command.Caller.AccountId,
            now,
            null,
            new ImportSnapshot(
                blob,
                address,
                now,
                Convert.ToHexStringLower(SHA256.HashData(command.Html)),
                "text/html",
                command.Html.LongLength,
                "utf-8"
            ),
            Kind: ImportSourceKind.Url
        );
        try
        {
            await imports.AddAsync(householdId, import, cancellationToken);
        }
        catch
        {
            await blobs.RemoveAsync(householdId, blob, CancellationToken.None);
            throw;
        }
        return (Result.Ok(import), [new BuildImportDraft(command.Caller, import.Id)]);
    }
}
