using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Households;
using KungFood.Domain.Live;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using KungFood.Testing;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Pantry;

public class ChangingThePantryInBatches
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static PantryBatchEntry AddLocation(string name) =>
        new(PantryBatchAction.AddLocation, Location: name);

    private static PantryBatchEntry Add(string name, string? amount = null) =>
        new(PantryBatchAction.Add, name, Amount: amount);

    private static PantryBatchEntry Remove(Guid id) =>
        new(PantryBatchAction.Remove, Id: id.ToString());

    private static PantryBatchEntry Set(Guid id, string? state = null, string? useBy = null) =>
        new(PantryBatchAction.Set, Id: id.ToString(), State: state, UseBy: useBy);

    private Task<Result<PantryUpdate>> Update(
        Caller who,
        IReadOnlyList<PantryBatchEntry?> entries,
        bool confirm = false
    ) => App.Send<Result<PantryUpdate>>(new UpdatePantry(who, entries, confirm));

    /// <summary>A household with milk in a Fridge, at version 1.</summary>
    private async Task<(Caller Who, Guid Milk)> CreatePantryWithMilkAsync()
    {
        var who = await App.CreateHouseholdAsync();
        var made = await Update(who, [AddLocation("Fridge"), Add("milk")]);
        return (who, made.Value.Outcomes[1].Item!.Stock.Id);
    }

    private static List<(string, StockState, Quantity?)> ListStock(PantryView view) =>
        [
            .. view
                .Locations.SelectMany(l => l.Stock)
                .Select(s => (s.Name, s.Stock.State, s.Stock.Amount)),
        ];

    [Test]
    public async Task A_batch_is_one_version_and_one_notice_and_keeps_amounts_exactly()
    {
        var (who, milk) = await CreatePantryWithMilkAsync();

        var update = await Update(
            who,
            [
                AddLocation("Cupboard"),
                Set(milk, "low"),
                new(PantryBatchAction.Add, "flour", Location: "Cupboard", Amount: "1 1/2 lb"),
            ]
        );

        await Assert.That(update.Value.Applied).IsTrue();
        await Assert
            .That(update.Value.Locations)
            .IsEquivalentTo(["Fridge", "Cupboard"], CollectionOrdering.Matching);
        var view = await App.GetPantryAsync(who);
        await Assert.That(view.Version).IsEqualTo(2);
        await Assert
            .That(ListStock(view))
            .IsEquivalentTo([
                ("Milk", StockState.Low, null),
                (
                    "Flour",
                    StockState.Have,
                    (Quantity?)Quantity.Exact(new Rational(3, 2), Unit.Pound)
                ),
            ]);
        await Assert
            .That(App.Notices.GetNoticesSentTo(who.HouseholdId))
            .IsEquivalentTo([
                new HouseholdNotice(who.HouseholdId, LiveEntity.Pantry, 1),
                new HouseholdNotice(who.HouseholdId, LiveEntity.Pantry, 2),
            ]);
    }

    [Test]
    public async Task A_removal_without_confirmation_keeps_nothing_and_says_what_would_go()
    {
        var (who, milk) = await CreatePantryWithMilkAsync();
        PantryBatchEntry[] entries = [Set(milk, "low"), Remove(milk), Remove(Guid.NewGuid())];

        var held = await Update(who, entries);

        await Assert.That(held.Value.Applied).IsFalse();
        await Assert
            .That(held.Value.WouldRemove.Select(i => (i.Name, i.Location, i.Stock.State)))
            .IsEquivalentTo([("Milk", "Fridge", StockState.Have)]);
        await Assert.That(held.Value.Outcomes[2].Refusal).IsEqualTo(PantryBatchRefusal.NoSuchItem);
        var view = await App.GetPantryAsync(who);
        await Assert.That(view.Version).IsEqualTo(1);
        await Assert
            .That(ListStock(view))
            .IsEquivalentTo([("Milk", StockState.Have, (Quantity?)null)]);
        await Assert.That(App.Notices.GetNoticesSentTo(who.HouseholdId).Count).IsEqualTo(1);

        var confirmed = await Update(who, entries, confirm: true);

        await Assert.That(confirmed.Value.Applied).IsTrue();
        var after = await App.GetPantryAsync(who);
        await Assert.That(after.Version).IsEqualTo(2);
        await Assert.That(ListStock(after)).IsEmpty();
    }

    [Test]
    public async Task A_refused_entry_keeps_nothing_of_itself_and_the_others_are_kept()
    {
        var (who, milk) = await CreatePantryWithMilkAsync();

        var update = await Update(who, [Set(milk, "out", "2027-01-02"), Add("flour")]);

        await Assert
            .That(update.Value.Outcomes.Select(o => o.Status))
            .IsEquivalentTo(
                [PantryBatchStatus.Refused, PantryBatchStatus.Added],
                CollectionOrdering.Matching
            );
        await Assert
            .That(ListStock(await App.GetPantryAsync(who)))
            .IsEquivalentTo([
                ("Flour", StockState.Have, (Quantity?)null),
                ("Milk", StockState.Have, null),
            ]);
    }

    [Test]
    public async Task Entries_that_change_nothing_keep_the_version_and_send_no_notice()
    {
        var (who, milk) = await CreatePantryWithMilkAsync();

        var update = await Update(who, [Add("milk"), Set(milk, "have")]);

        await Assert.That(update.Value.Applied).IsTrue();
        await Assert.That((await App.GetPantryAsync(who)).Version).IsEqualTo(1);
        await Assert.That(App.Notices.GetNoticesSentTo(who.HouseholdId).Count).IsEqualTo(1);
    }

    [Test]
    public async Task Another_households_item_is_no_item_of_the_pantry()
    {
        var (who, milk) = await CreatePantryWithMilkAsync();
        var other = await App.CreateHouseholdAsync();

        var update = await Update(other, [Set(milk, "out"), Remove(milk)], confirm: true);

        await Assert
            .That(update.Value.Outcomes.Select(o => o.Refusal))
            .IsEquivalentTo([
                (PantryBatchRefusal?)PantryBatchRefusal.NoSuchItem,
                PantryBatchRefusal.NoSuchItem,
            ]);
        await Assert
            .That(ListStock(await App.GetPantryAsync(who)))
            .IsEquivalentTo([("Milk", StockState.Have, (Quantity?)null)]);
    }

    [Test]
    public async Task A_batch_holds_1_to_100_entries()
    {
        var who = await App.CreateHouseholdAsync();

        var none = await Update(who, []);
        var tooMany = await Update(who, [.. Enumerable.Repeat(AddLocation("Fridge"), 101)]);

        await Assert.That(none.HasError<PantryBatchSizeInvalid>()).IsTrue();
        await Assert.That(tooMany.HasError<PantryBatchSizeInvalid>()).IsTrue();
        await Assert.That((await App.GetPantryAsync(who)).Locations).IsEmpty();
    }
}
