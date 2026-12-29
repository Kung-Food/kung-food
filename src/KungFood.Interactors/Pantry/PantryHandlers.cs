using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Households;
using KungFood.Domain.Live;
using KungFood.Domain.Pantry;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Pantry;

/// <summary>Reads the pantry and changes its locations and foods.</summary>
[WolverineHandler]
public static class PantryHandlers
{
    public static async Task<Result<PantryView>> Handle(
        GetPantry query,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        Result.Ok(
            PantryRules.BuildView(
                await pantry.GetAsync(query.Caller.HouseholdId, cancellationToken),
                await foods.GetAsync(cancellationToken)
            )
        );

    public static async Task<Result<PantryUpdate>> Handle(
        UpdatePantry command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (command.Entries.Count is 0 or > PantryBatch.MaxEntries)
            return Result.Fail<PantryUpdate>(new PantryBatchSizeInvalid());

        var householdId = command.Caller.HouseholdId;
        var catalogue = await foods.GetAsync(cancellationToken);
        PantryUpdate? answer = null;
        var kept = await pantry.UpdateAsync(
            householdId,
            current =>
            {
                var batch = PantryBatch.Apply(
                    current,
                    command.Entries,
                    catalogue,
                    Guid.CreateVersion7
                );
                var held = batch.HasRemoval && !command.Confirm;
                var stands = held ? current : batch.Pantry;
                answer = new PantryUpdate(
                    !held,
                    batch.Outcomes,
                    held ? PantryBatch.FindItemsToRemove(current, batch, catalogue) : [],
                    [.. stands.Locations.Select(l => l.Name)]
                );
                return held || !batch.HasChange ? null : batch.Pantry;
            },
            cancellationToken
        );
        if (kept is not null)
            await notices.NotifyChangedAsync(
                householdId,
                LiveEntity.Pantry,
                kept.Version,
                cancellationToken
            );
        return Result.Ok(answer!);
    }

    public static Task<Result<PantryView>> Handle(
        AddPantryLocation command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.AddLocation(current, Guid.CreateVersion7(), command.Name),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<PantryView>> Handle(
        RenamePantryLocation command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.RenameLocation(current, command.LocationId, command.Name),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<PantryView>> Handle(
        ReorderPantryLocations command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.Reorder(current, command.LocationIds),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<PantryView>> Handle(
        RemovePantryLocation command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.RemoveLocation(current, command.LocationId),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static async Task<Result<PantryView>> Handle(
        StockPantryFood command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (
            !PantryRules.TryParseAmount(
                command.AmountNumerator,
                command.AmountDenominator,
                command.AmountUnit,
                out var amount
            )
        )
            return Result.Fail<PantryView>(new PantryAmountInvalid());
        var (item, problem) = PantryRules.ResolveItem(
            command.FoodId,
            command.Name,
            await foods.GetAsync(cancellationToken)
        );
        if (item is null)
            return Result.Fail<PantryView>(ToError(problem!.Value));

        return await ChangeAsync(
            command.Caller,
            current =>
                PantryRules.AddStock(
                    current,
                    command.LocationId,
                    Guid.CreateVersion7(),
                    item.FoodId,
                    command.State,
                    amount,
                    item.OwnName
                ),
            pantry,
            notices,
            foods,
            cancellationToken
        );
    }

    public static async Task<Result<PantryView>> Handle(
        MarkPantryFoodsOnHand command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var catalogue = await foods.GetAsync(cancellationToken);
        var (placements, problem) = PantryRules.ResolvePlacements(command.Entries, catalogue);
        if (placements is null)
            return Result.Fail<PantryView>(ToError(problem!.Value));

        List<RememberedBarcode> remember = [];
        foreach (var entry in placements.Where(e => e.Barcode is not null))
        {
            if (!Barcode.TryParse(entry.Barcode, out var barcode))
                return Result.Fail<PantryView>(new PantryBarcodeInvalid());
            if (entry.FoodId is null)
                continue;
            remember.RemoveAll(r => r.Barcode == barcode);
            remember.Add(new RememberedBarcode(barcode, entry.FoodId));
        }

        return await ChangeAsync(
            command.Caller,
            current => PantryRules.StockFoods(current, placements, Guid.CreateVersion7),
            pantry,
            notices,
            foods,
            cancellationToken,
            remember
        );
    }

    public static async Task<Result<PantryView>> Handle(
        SetPantryStocks command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        List<PantryStockEntry> entries = [];
        foreach (var setting in command.Entries)
        {
            if (
                !PantryRules.TryParseAmount(
                    setting.AmountNumerator,
                    setting.AmountDenominator,
                    setting.AmountUnit,
                    out var amount
                )
            )
                return Result.Fail<PantryView>(new PantryAmountInvalid());
            entries.Add(
                new PantryStockEntry(setting.StockId, setting.State, amount, setting.UseBy)
            );
        }

        return await ChangeAsync(
            command.Caller,
            current => PantryRules.SetStocks(current, entries),
            pantry,
            notices,
            foods,
            cancellationToken
        );
    }

    public static Task<Result<PantryView>> Handle(
        SetPantryStockState command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.SetState(current, command.StockId, command.State),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static async Task<Result<PantryView>> Handle(
        SetPantryStockAmount command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (
            !PantryRules.TryParseAmount(
                command.AmountNumerator,
                command.AmountDenominator,
                command.AmountUnit,
                out var amount
            )
        )
            return Result.Fail<PantryView>(new PantryAmountInvalid());

        return await ChangeAsync(
            command.Caller,
            current => PantryRules.SetAmount(current, command.StockId, amount),
            pantry,
            notices,
            foods,
            cancellationToken
        );
    }

    public static Task<Result<PantryView>> Handle(
        SetPantryStockUseBy command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.SetUseBy(current, command.StockId, command.UseBy),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<PantryView>> Handle(
        MovePantryStock command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.MoveStock(current, command.StockId, command.LocationId),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<PantryView>> Handle(
        CopyPantryStock command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current =>
                PantryRules.CopyStock(
                    current,
                    command.StockId,
                    command.LocationId,
                    Guid.CreateVersion7()
                ),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static async Task<Result<PantryView>> Handle(
        LinkPantryStock command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if ((await foods.GetAsync(cancellationToken)).Find(command.FoodId ?? "") is not { } food)
            return Result.Fail<PantryView>(new PantryFoodUnknown());

        return await ChangeAsync(
            command.Caller,
            current => PantryRules.LinkStock(current, command.StockId, food.Id),
            pantry,
            notices,
            foods,
            cancellationToken
        );
    }

    public static Task<Result<PantryView>> Handle(
        RemovePantryStock command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.RemoveStock(current, command.StockId),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    /// <summary>Applies a change to the pantry and returns its view; a no-op keeps the version.</summary>
    private static async Task<Result<PantryView>> ChangeAsync(
        Caller caller,
        Func<HouseholdPantry, PantryChange> change,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken,
        IReadOnlyList<RememberedBarcode>? remember = null
    )
    {
        PantryProblem? refused = null;
        var kept = await pantry.UpdateAsync(
            caller.HouseholdId,
            current =>
            {
                var made = change(current);
                refused = made.Problem;
                return made;
            },
            remember ?? [],
            cancellationToken
        );
        if (refused is { } problem)
            return Result.Fail<PantryView>(ToError(problem));

        var catalogue = await foods.GetAsync(cancellationToken);
        if (kept is null)
            return Result.Ok(
                PantryRules.BuildView(
                    await pantry.GetAsync(caller.HouseholdId, cancellationToken),
                    catalogue
                )
            );

        await notices.NotifyChangedAsync(
            caller.HouseholdId,
            LiveEntity.Pantry,
            kept.Version,
            cancellationToken
        );
        return Result.Ok(PantryRules.BuildView(kept, catalogue));
    }

    private static Error ToError(PantryProblem problem) =>
        problem switch
        {
            PantryProblem.NameMissing or PantryProblem.NameTooLong => new PantryNameInvalid(
                problem
            ),
            PantryProblem.NameTaken => new PantryNameTaken(),
            PantryProblem.NoSuchLocation => new NoSuchPantryLocation(),
            PantryProblem.NoSuchStock => new NoSuchPantryStock(),
            PantryProblem.FoodAlreadyStocked => new PantryFoodAlreadyStocked(),
            PantryProblem.OrderInvalid => new PantryOrderInvalid(),
            PantryProblem.EntriesInvalid => new PantryEntriesInvalid(),
            PantryProblem.UseByInvalid => new PantryUseByInvalid(),
            PantryProblem.ItemNameInvalid => new PantryItemNameInvalid(),
            PantryProblem.FoodUnknown => new PantryFoodUnknown(),
            _ => throw new ArgumentOutOfRangeException(nameof(problem)),
        };
}
