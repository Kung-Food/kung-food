using System.Globalization;
using KungFood.Domain.Foods;
using KungFood.Kitchen;

namespace KungFood.Domain.Pantry;

/// <summary>A batch of changes to a pantry, each made by the rules of <see cref="PantryRules"/>.</summary>
public static class PantryBatch
{
    public const int MaxEntries = 100;

    private const string Clearing = "none";

    /// <summary>
    /// The pantry after every entry in order, and what became of each. An entry is all or nothing: one that cannot be made is refused,
    /// keeps nothing, and the others go on. A blank field is as if left out.
    /// </summary>
    public static PantryBatchResult Apply(
        HouseholdPantry pantry,
        IReadOnlyList<PantryBatchEntry?> entries,
        FoodCatalogue catalogue,
        Func<Guid> newId
    )
    {
        var current = pantry;
        List<PantryBatchOutcome> outcomes = [];
        foreach (var written in entries)
        {
            var entry = written is null ? null : LeaveOutBlanks(written);
            var (next, outcome) = entry switch
            {
                null => Refuse(current, entry, PantryBatchRefusal.EntryMissing),
                { Action: null } => Refuse(current, entry, PantryBatchRefusal.ActionUnknown),
                _ when FindFieldNotTaken(entry) is { } field => (
                    current,
                    new PantryBatchOutcome(
                        entry,
                        PantryBatchStatus.Refused,
                        Refusal: PantryBatchRefusal.FieldNotTaken,
                        Field: field
                    )
                ),
                { Action: PantryBatchAction.Add } => AddItem(current, entry, catalogue, newId),
                { Action: PantryBatchAction.Set } => SetItem(current, entry, catalogue),
                { Action: PantryBatchAction.Remove } => RemoveItem(current, entry, catalogue),
                _ => AddLocation(current, entry, newId),
            };
            current = next;
            outcomes.Add(outcome);
        }
        return new PantryBatchResult(
            current,
            [.. outcomes.Select(o => RefreshItem(current, o, catalogue))]
        );
    }

    /// <summary>The items the removals of a batch would take off, each as <paramref name="before"/> has it.</summary>
    public static IReadOnlyList<PantryBatchItem> FindItemsToRemove(
        HouseholdPantry before,
        PantryBatchResult result,
        FoodCatalogue catalogue
    ) =>
        [
            .. result
                .Outcomes.Where(o => o.Status == PantryBatchStatus.Removed)
                .Select(o => FindItem(before, o.Item!.Stock.Id, catalogue) ?? o.Item!),
        ];

    private static PantryBatchEntry LeaveOutBlanks(PantryBatchEntry entry)
    {
        static string? KeepStated(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

        var others = entry.OtherFields?.Where(f => KeepStated(f.Value) is not null).ToDictionary();
        return entry with
        {
            Name = KeepStated(entry.Name),
            FoodId = KeepStated(entry.FoodId),
            Id = KeepStated(entry.Id),
            Location = KeepStated(entry.Location),
            State = KeepStated(entry.State),
            Amount = KeepStated(entry.Amount),
            UseBy = KeepStated(entry.UseBy),
            OtherFields = others is { Count: > 0 } ? others : null,
        };
    }

    private static string? FindFieldNotTaken(PantryBatchEntry entry)
    {
        if (entry.OtherFields is { } others)
            return others.Keys.First();
        string[] taken = entry.Action switch
        {
            PantryBatchAction.Add => ["name", "foodId", "location", "state", "amount", "useBy"],
            PantryBatchAction.Set => ["id", "foodId", "location", "state", "amount", "useBy"],
            PantryBatchAction.Remove => ["id"],
            _ => ["location"],
        };
        (string Name, string? Value)[] fields =
        [
            ("name", entry.Name),
            ("foodId", entry.FoodId),
            ("id", entry.Id),
            ("location", entry.Location),
            ("state", entry.State),
            ("amount", entry.Amount),
            ("useBy", entry.UseBy),
        ];
        return fields.FirstOrDefault(f => f.Value is not null && !taken.Contains(f.Name)).Name;
    }

    private static (HouseholdPantry, PantryBatchOutcome) AddItem(
        HouseholdPantry pantry,
        PantryBatchEntry entry,
        FoodCatalogue catalogue,
        Func<Guid> newId
    )
    {
        if ((entry.Name is null) == (entry.FoodId is null))
            return Refuse(pantry, entry, PantryBatchRefusal.NameOrFoodNeeded);
        var (item, problem) = PantryRules.ResolveItem(entry.FoodId, entry.Name, catalogue);
        if (item is null)
            return Refuse(pantry, entry, ToRefusal(problem!.Value));

        var state = StockState.Have;
        if (entry.State is not null && !TryReadState(entry.State, out state))
            return Refuse(pantry, entry, PantryBatchRefusal.StateUnknown);
        Quantity? amount = null;
        if (entry.Amount is not null && !PantryAmounts.TryReadAmount(entry.Amount, out amount))
            return Refuse(pantry, entry, PantryBatchRefusal.AmountInvalid);
        DateOnly? useBy = null;
        if (entry.UseBy is not null && !TryReadDay(entry.UseBy, out useBy))
            return Refuse(pantry, entry, PantryBatchRefusal.UseByInvalid);

        var wanted = new PantryStock(Guid.Empty, item.FoodId, state, amount, OwnName: item.OwnName);
        PantryLocation? location;
        if (entry.Location is not null)
        {
            location = PantryRules.FindLocationByName(pantry, entry.Location);
            if (location is null)
                return RefuseLocation(pantry, entry, PantryBatchRefusal.NoSuchLocation);
        }
        else
        {
            var holding = PantryRules.FindLocationsHolding(pantry, wanted);
            location =
                holding.Count == 1 ? holding[0]
                : pantry.Locations.Count == 1 ? pantry.Locations[0]
                : null;
            if (location is null)
                return RefuseLocation(pantry, entry, PantryBatchRefusal.LocationNeeded);
        }

        var there = location.Stock.FirstOrDefault(s => PantryRules.IsSameThing(s, wanted));
        if (
            there is { Amount: not null }
            && there.State != StockState.Out
            && amount is not null
            && !amount.Equals(there.Amount)
        )
            return (
                pantry,
                new PantryBatchOutcome(
                    entry,
                    PantryBatchStatus.Refused,
                    FindItem(pantry, there.Id, catalogue),
                    PantryBatchRefusal.AmountThere
                )
            );

        var id = there?.Id ?? newId();
        List<Func<HouseholdPantry, PantryChange>> parts =
        [
            there is null
                ? p =>
                    PantryRules.AddStock(
                        p,
                        location.Id,
                        id,
                        item.FoodId,
                        state,
                        amount,
                        item.OwnName
                    )
                : p => PantryRules.SetState(p, id, state),
        ];
        if (there is not null && amount is not null)
            parts.Add(p => PantryRules.SetAmount(p, id, amount));
        if (useBy is not null)
            parts.Add(p => PantryRules.SetUseBy(p, id, useBy));

        var (changed, refused) = ApplyParts(pantry, parts);
        if (refused is { } why)
            return Refuse(pantry, entry, ToRefusal(why));
        var status =
            there is null ? PantryBatchStatus.Added
            : ReferenceEquals(changed, pantry) ? PantryBatchStatus.Unchanged
            : PantryBatchStatus.Changed;
        return (
            changed,
            new PantryBatchOutcome(
                entry,
                status,
                FindItem(changed, id, catalogue),
                LooksLike: item.OwnName is null ? null : catalogue.Match(item.OwnName)
            )
        );
    }

    private static (HouseholdPantry, PantryBatchOutcome) SetItem(
        HouseholdPantry pantry,
        PantryBatchEntry entry,
        FoodCatalogue catalogue
    )
    {
        if (!Guid.TryParse(entry.Id, out var id))
            return Refuse(pantry, entry, PantryBatchRefusal.IdInvalid);
        if (PantryRules.FindStock(pantry, id) is not { } stock)
            return Refuse(pantry, entry, PantryBatchRefusal.NoSuchItem);
        if (entry is { FoodId: null, State: null, Amount: null, UseBy: null, Location: null })
            return Refuse(pantry, entry, PantryBatchRefusal.NothingToSet);

        List<Func<HouseholdPantry, PantryChange>> parts = [];
        Func<HouseholdPantry, PantryChange>? link = null;
        if (entry.FoodId is { } foodId && foodId != stock.FoodId)
        {
            if (catalogue.Find(foodId) is null)
                return Refuse(pantry, entry, PantryBatchRefusal.FoodUnknown);
            if (stock.OwnName is null)
                return Refuse(pantry, entry, PantryBatchRefusal.NotAnOwnItem);
            link = p => PantryRules.LinkStock(p, id, foodId);
            parts.Add(link);
        }
        if (entry.State is not null)
        {
            if (!TryReadState(entry.State, out var state))
                return Refuse(pantry, entry, PantryBatchRefusal.StateUnknown);
            parts.Add(p => PantryRules.SetState(p, id, state));
        }
        if (entry.Amount is not null)
        {
            Quantity? amount = null;
            if (!IsClearing(entry.Amount) && !PantryAmounts.TryReadAmount(entry.Amount, out amount))
                return Refuse(pantry, entry, PantryBatchRefusal.AmountInvalid);
            parts.Add(p => PantryRules.SetAmount(p, id, amount));
        }
        if (entry.UseBy is not null)
        {
            DateOnly? useBy = null;
            if (!IsClearing(entry.UseBy) && !TryReadDay(entry.UseBy, out useBy))
                return Refuse(pantry, entry, PantryBatchRefusal.UseByInvalid);
            parts.Add(p => PantryRules.SetUseBy(p, id, useBy));
        }
        Func<HouseholdPantry, PantryChange>? move = null;
        if (entry.Location is not null)
        {
            if (PantryRules.FindLocationByName(pantry, entry.Location) is not { } to)
                return RefuseLocation(pantry, entry, PantryBatchRefusal.NoSuchLocation);
            move = p => PantryRules.MoveStock(p, id, to.Id);
            parts.Add(move);
        }

        var (changed, refused) = ApplyParts(pantry, parts);
        if (refused is not null && link is not null && move is not null)
        {
            var moved = ApplyParts(pantry, [move, .. parts.Where(p => p != move)]);
            if (moved.Refused is null)
                (changed, refused) = moved;
        }
        if (refused is { } why)
            return Refuse(pantry, entry, ToRefusal(why));
        return (
            changed,
            new PantryBatchOutcome(
                entry,
                ReferenceEquals(changed, pantry)
                    ? PantryBatchStatus.Unchanged
                    : PantryBatchStatus.Changed,
                FindItem(changed, id, catalogue)
            )
        );
    }

    private static (HouseholdPantry, PantryBatchOutcome) RemoveItem(
        HouseholdPantry pantry,
        PantryBatchEntry entry,
        FoodCatalogue catalogue
    )
    {
        if (!Guid.TryParse(entry.Id, out var id))
            return Refuse(pantry, entry, PantryBatchRefusal.IdInvalid);
        var item = FindItem(pantry, id, catalogue);
        var change = PantryRules.RemoveStock(pantry, id);
        return change.Problem is { } problem
            ? Refuse(pantry, entry, ToRefusal(problem))
            : (change.Changed!, new PantryBatchOutcome(entry, PantryBatchStatus.Removed, item));
    }

    private static (HouseholdPantry, PantryBatchOutcome) AddLocation(
        HouseholdPantry pantry,
        PantryBatchEntry entry,
        Func<Guid> newId
    )
    {
        var change = PantryRules.AddLocation(pantry, newId(), entry.Location);
        return change.Problem is { } problem
            ? Refuse(pantry, entry, ToRefusal(problem))
            : (change.Changed!, new PantryBatchOutcome(entry, PantryBatchStatus.LocationAdded));
    }

    /// <summary>The parts of one entry in order; the first refusal ends them. The pantry given back is the same one when no part changed it.</summary>
    private static (HouseholdPantry Pantry, PantryProblem? Refused) ApplyParts(
        HouseholdPantry pantry,
        IEnumerable<Func<HouseholdPantry, PantryChange>> parts
    )
    {
        var current = pantry;
        foreach (var part in parts)
        {
            var change = part(current);
            if (change.Problem is { } problem)
                return (pantry, problem);
            current = change.Changed ?? current;
        }
        return (current, null);
    }

    private static PantryBatchItem? FindItem(
        HouseholdPantry pantry,
        Guid stockId,
        FoodCatalogue catalogue
    )
    {
        if (PantryRules.FindStockLocation(pantry, stockId) is not { } location)
            return null;
        var stock = location.Stock.Single(s => s.Id == stockId);
        return new PantryBatchItem(
            stock,
            PantryRules.FindStockName(stock, catalogue),
            location.Name
        );
    }

    /// <summary>
    /// The outcome with its item, and what is offered for it, as the whole batch leaves them. An item the batch then removes keeps what it
    /// was added or changed to; one it left unchanged is not answered at all.
    /// </summary>
    private static PantryBatchOutcome RefreshItem(
        HouseholdPantry pantry,
        PantryBatchOutcome outcome,
        FoodCatalogue catalogue
    )
    {
        if (
            outcome.Status is PantryBatchStatus.Removed or PantryBatchStatus.Refused
            || outcome.Item is not { } item
        )
            return outcome;
        if (FindItem(pantry, item.Stock.Id, catalogue) is not { } now)
            return outcome with
            {
                Item = outcome.Status == PantryBatchStatus.Unchanged ? null : item,
                LooksLike = null,
            };
        var looksLike = now.Stock.OwnName is null ? null : outcome.LooksLike;
        return outcome with
        {
            Item = now,
            LooksLike = looksLike,
            LooksLikeThere =
                looksLike is not null
                && PantryRules
                    .FindStockLocation(pantry, now.Stock.Id)!
                    .Stock.Any(s => s.FoodId == looksLike.Id),
        };
    }

    private static (HouseholdPantry, PantryBatchOutcome) Refuse(
        HouseholdPantry pantry,
        PantryBatchEntry? entry,
        PantryBatchRefusal refusal
    ) => (pantry, new PantryBatchOutcome(entry, PantryBatchStatus.Refused, Refusal: refusal));

    private static (HouseholdPantry, PantryBatchOutcome) RefuseLocation(
        HouseholdPantry pantry,
        PantryBatchEntry entry,
        PantryBatchRefusal refusal
    ) =>
        (
            pantry,
            new PantryBatchOutcome(
                entry,
                PantryBatchStatus.Refused,
                Refusal: refusal,
                Locations: [.. pantry.Locations.Select(l => l.Name)]
            )
        );

    private static bool IsClearing(string text) =>
        text.Trim().Equals(Clearing, StringComparison.OrdinalIgnoreCase);

    private static bool TryReadState(string text, out StockState state)
    {
        StockState? read = text.Trim().ToLowerInvariant() switch
        {
            "have" => StockState.Have,
            "low" => StockState.Low,
            "out" => StockState.Out,
            _ => null,
        };
        state = read ?? StockState.Have;
        return read is not null;
    }

    private static bool TryReadDay(string text, out DateOnly? day)
    {
        var read = DateOnly.TryParseExact(
            text.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsed
        );
        day = read ? parsed : null;
        return read;
    }

    private static PantryBatchRefusal ToRefusal(PantryProblem problem) =>
        problem switch
        {
            PantryProblem.NameMissing => PantryBatchRefusal.LocationNameMissing,
            PantryProblem.NameTooLong => PantryBatchRefusal.LocationNameTooLong,
            PantryProblem.NameTaken => PantryBatchRefusal.LocationNameTaken,
            PantryProblem.NoSuchLocation => PantryBatchRefusal.NoSuchLocation,
            PantryProblem.NoSuchStock => PantryBatchRefusal.NoSuchItem,
            PantryProblem.FoodAlreadyStocked => PantryBatchRefusal.AlreadyThere,
            PantryProblem.UseByInvalid => PantryBatchRefusal.UseByInvalid,
            PantryProblem.ItemNameInvalid => PantryBatchRefusal.NameInvalid,
            PantryProblem.FoodUnknown => PantryBatchRefusal.FoodUnknown,
            _ => throw new ArgumentOutOfRangeException(nameof(problem)),
        };
}
