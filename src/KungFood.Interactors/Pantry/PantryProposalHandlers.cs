using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Foods;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Domain.Pantry;
using KungFood.Interactors.Imports;
using KungFood.Interactors.Models;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Pantry;

/// <summary>Proposes foods for the pantry from photos, a receipt or a barcode; a member adds them.</summary>
[WolverineHandler]
public static class PantryProposalHandlers
{
    public static Task<Result<PantryPhotoProposal>> Handle(
        ProposePantryFoodsFromPhotos query,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        IImageProcessor images,
        ModelCaller models,
        CancellationToken cancellationToken
    ) =>
        ProposeFromPicturesAsync(
            query.Caller,
            query.Photos,
            ModelCapability.ReadPantryPhoto,
            PantryPhotoPrompt.Instructions,
            PantryPhotoPrompt.Input,
            pantry,
            foods,
            images,
            models,
            cancellationToken
        );

    public static Task<Result<PantryPhotoProposal>> Handle(
        ProposePantryFoodsFromReceipt query,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        IImageProcessor images,
        ModelCaller models,
        CancellationToken cancellationToken
    ) =>
        ProposeFromPicturesAsync(
            query.Caller,
            query.Photos,
            ModelCapability.ReadReceipt,
            PantryReceiptPrompt.Instructions,
            PantryReceiptPrompt.Input,
            pantry,
            foods,
            images,
            models,
            cancellationToken
        );

    private static async Task<Result<PantryPhotoProposal>> ProposeFromPicturesAsync(
        Caller caller,
        IReadOnlyList<byte[]> photos,
        ModelCapability capability,
        string instructions,
        string input,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        IImageProcessor images,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        if (photos.Count is 0 or > PantryPhotoReading.MaxPhotos)
            return Result.Fail<PantryPhotoProposal>(new PantryPhotosInvalid());
        if (photos.Any(p => p.LongLength > PantryPhotoReading.MaxPhotoBytes))
            return Result.Fail<PantryPhotoProposal>(new PantryPhotoTooLarge());
        if (
            photos.Any(p =>
                p.Length == 0 || ImportFileTypes.Detect(p) is not { } kind || !kind.IsPicture()
            )
        )
            return Result.Fail<PantryPhotoProposal>(new PantryPhotosInvalid());

        List<ModelAttachment> attachments = [];
        foreach (var photo in photos)
        {
            if (
                await ImportScanReading.RenderUprightJpegAsync(photo, images, cancellationToken)
                is not { } jpeg
            )
                return Result.Fail<PantryPhotoProposal>(new PantryPhotosInvalid());
            attachments.Add(new ModelAttachment(jpeg, ImportFileTypes.JpegContentType));
        }

        var asked = await models.AskAsync<PantryPhotoAnswer>(
            caller,
            capability,
            instructions,
            input,
            attachments,
            cancellationToken
        );
        if (asked.IsFailed)
            return asked.ToResult<PantryPhotoProposal>();

        return Result.Ok(
            PantryPhotoReading.Read(
                asked.Value.Value,
                await foods.GetAsync(cancellationToken),
                await pantry.GetAsync(caller.HouseholdId, cancellationToken)
            )
        );
    }

    public static async Task<Result<PantryBarcodeLookup>> Handle(
        LookUpPantryBarcode query,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        IProductLookup products,
        CancellationToken cancellationToken
    )
    {
        if (!Barcode.TryParse(query.Barcode, out var barcode))
            return Result.Fail<PantryBarcodeLookup>(new PantryBarcodeInvalid());

        var householdId = query.Caller.HouseholdId;
        var catalogue = await foods.GetAsync(cancellationToken);
        var current = await pantry.GetAsync(householdId, cancellationToken);

        PantryPhotoFood? ToPhotoFood(Food food) =>
            new(food.Id, food.Name, PantryPhotoReading.FindStockingLocation(current, food.Id));

        if (
            await pantry.FindFoodByBarcodeAsync(householdId, barcode, cancellationToken) is { } id
            && catalogue.Find(id) is { } remembered
        )
            return Result.Ok(
                new PantryBarcodeLookup(
                    barcode.Digits,
                    PantryBarcodeSource.Household,
                    ToPhotoFood(remembered),
                    null
                )
            );

        var outcome = await products.FindAsync(barcode, cancellationToken);
        if (outcome.Kind == ProductLookupKind.Unavailable)
            return Result.Fail<PantryBarcodeLookup>(new BarcodeLookupUnavailable());
        if (!outcome.IsFound)
            return Result.Ok(
                new PantryBarcodeLookup(barcode.Digits, PantryBarcodeSource.None, null, null)
            );

        var match = BarcodeProductMatcher.MatchProduct(outcome.Product, catalogue);
        return Result.Ok(
            new PantryBarcodeLookup(
                barcode.Digits,
                PantryBarcodeSource.OpenFoodFacts,
                match.Food is null ? null : ToPhotoFood(match.Food),
                match.ProductName
            )
        );
    }
}
