using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Pantry;

public class ChangingThePantryInOneBatch
{
    private static readonly FoodCatalogue Catalogue = new([
        new Food("milk", "Milk", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("flour", "Flour", [], FoodCategory.BakingStaple, FoodAisle.BakingAndSweeteners),
        new Food("spinach", "Spinach", [], FoodCategory.Vegetable, FoodAisle.Produce),
    ]);

    private static readonly Guid Fridge = Guid.Parse("00000000-0000-4000-8000-00000000000a");
    private static readonly Guid Cupboard = Guid.Parse("00000000-0000-4000-8000-00000000000b");
    private static readonly Guid Milk = Guid.Parse("00000000-0000-4000-8000-0000000000c1");
    private static readonly Guid Flour = Guid.Parse("00000000-0000-4000-8000-0000000000c2");
    private static readonly Guid Crisp = Guid.Parse("00000000-0000-4000-8000-0000000000c3");
    private static readonly DateOnly Friday = new(2026, 12, 18);

    private static readonly Quantity TwoPounds = Quantity.Exact(2, Unit.Pound);

    private static readonly HouseholdPantry Stocked = new([
        new(Fridge, "Fridge", [new PantryStock(Milk, "milk", StockState.Low, null, Friday)]),
        new(
            Cupboard,
            "Cupboard",
            [
                new PantryStock(Flour, "flour", StockState.Have, TwoPounds),
                new PantryStock(Crisp, null, StockState.Have, null, OwnName: "chili crisp"),
            ]
        ),
    ]);

    private static PantryBatchResult Apply(params PantryBatchEntry?[] entries) =>
        PantryBatch.Apply(Stocked, entries, Catalogue, Guid.NewGuid);

    private static PantryBatchEntry Add(
        string? name,
        string? location = null,
        string? state = null,
        string? amount = null,
        string? useBy = null,
        string? foodId = null
    ) =>
        new(
            PantryBatchAction.Add,
            name,
            foodId,
            Location: location,
            State: state,
            Amount: amount,
            UseBy: useBy
        );

    private static PantryBatchEntry Set(
        Guid id,
        string? state = null,
        string? amount = null,
        string? useBy = null,
        string? location = null,
        string? foodId = null
    ) =>
        new(
            PantryBatchAction.Set,
            FoodId: foodId,
            Id: id.ToString(),
            Location: location,
            State: state,
            Amount: amount,
            UseBy: useBy
        );

    private static PantryBatchEntry Remove(string id) => new(PantryBatchAction.Remove, Id: id);

    private static PantryBatchEntry AddLocation(string? name) =>
        new(PantryBatchAction.AddLocation, Location: name);

    private static IReadOnlyList<PantryStock> ListStock(HouseholdPantry pantry) =>
        [.. pantry.Locations.SelectMany(l => l.Stock)];

    [Test]
    public async Task Adding_what_one_location_has_makes_that_item_have_and_adds_no_second()
    {
        var result = Apply(Add("milk"));

        await Assert.That(result.Outcomes[0].Status).IsEqualTo(PantryBatchStatus.Changed);
        await Assert.That(result.Outcomes[0].Item!.Location).IsEqualTo("Fridge");
        await Assert.That(ListStock(result.Pantry).Count).IsEqualTo(3);
        await Assert
            .That(PantryRules.FindStock(result.Pantry, Milk)!.State)
            .IsEqualTo(StockState.Have);
    }

    [Test]
    public async Task An_item_in_neither_of_two_locations_needs_a_location_and_both_are_named()
    {
        var result = Apply(Add("spinach"));

        await Assert.That(result.Outcomes[0].Refusal).IsEqualTo(PantryBatchRefusal.LocationNeeded);
        await Assert
            .That(result.Outcomes[0].Locations!)
            .IsEquivalentTo(["Fridge", "Cupboard"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_only_location_takes_an_item_and_a_location_can_be_made_in_the_same_batch()
    {
        var result = PantryBatch.Apply(
            HouseholdPantry.Empty,
            [AddLocation("Fridge"), Add("milk")],
            Catalogue,
            Guid.NewGuid
        );

        await Assert
            .That(result.Outcomes.Select(o => o.Status))
            .IsEquivalentTo(
                [PantryBatchStatus.LocationAdded, PantryBatchStatus.Added],
                CollectionOrdering.Matching
            );
        var stock = result.Pantry.Locations.Single().Stock.Single();
        await Assert.That(stock.FoodId).IsEqualTo("milk");
        await Assert.That(stock.State).IsEqualTo(StockState.Have);
    }

    [Test]
    public async Task A_location_named_in_any_case_is_that_location_and_an_unknown_one_is_refused()
    {
        var result = Apply(Add("spinach", " fridge "), Add("spinach", "Attic"));

        await Assert.That(result.Outcomes[0].Item!.Location).IsEqualTo("Fridge");
        await Assert.That(result.Outcomes[1].Refusal).IsEqualTo(PantryBatchRefusal.NoSuchLocation);
    }

    [Test]
    public async Task Words_the_catalogue_matches_are_kept_as_an_own_item_and_the_food_is_offered()
    {
        var result = Apply(
            Add("chili oil", "Cupboard"),
            Add("organic spinach", "Fridge"),
            Add("spinach", "Cupboard")
        );

        await Assert.That(result.Outcomes[0].Item!.Stock.OwnName).IsEqualTo("chili oil");
        await Assert.That(result.Outcomes[0].LooksLike).IsNull();
        await Assert.That(result.Outcomes[1].Item!.Stock.OwnName).IsEqualTo("organic spinach");
        await Assert.That(result.Outcomes[1].LooksLike!.Id).IsEqualTo("spinach");
        await Assert.That(result.Outcomes[2].Item!.Stock.FoodId).IsEqualTo("spinach");
        await Assert.That(result.Outcomes[2].LooksLike).IsNull();
    }

    [Test]
    public async Task Linking_an_own_item_keeps_its_id_state_amount_and_date()
    {
        var result = Apply(Add("organic spinach", "Fridge", "low", "3", "2027-01-02"));
        var own = result.Outcomes[0].Item!.Stock;

        var linked = PantryBatch.Apply(
            result.Pantry,
            [Set(own.Id, foodId: "spinach")],
            Catalogue,
            Guid.NewGuid
        );

        await Assert
            .That(linked.Outcomes[0].Item!.Stock)
            .IsEqualTo(own with { FoodId = "spinach", OwnName = null });
        await Assert.That(linked.Outcomes[0].Item!.Name).IsEqualTo("Spinach");
    }

    [Test]
    public async Task Only_an_own_item_is_linked_and_only_to_a_known_food()
    {
        var result = Apply(
            Set(Milk, foodId: "flour"),
            Set(Crisp, foodId: "gold"),
            Set(Crisp, foodId: "spinach", location: "Fridge"),
            Set(Crisp, foodId: "spinach")
        );

        await Assert.That(result.Outcomes[0].Refusal).IsEqualTo(PantryBatchRefusal.NotAnOwnItem);
        await Assert.That(result.Outcomes[1].Refusal).IsEqualTo(PantryBatchRefusal.FoodUnknown);
        await Assert.That(result.Outcomes[2].Status).IsEqualTo(PantryBatchStatus.Changed);
        await Assert.That(result.Outcomes[3].Status).IsEqualTo(PantryBatchStatus.Unchanged);
    }

    [Test]
    public async Task An_amount_is_never_added_up()
    {
        var result = Apply(Add("flour", amount: "1 lb"));

        await Assert.That(result.Outcomes[0].Refusal).IsEqualTo(PantryBatchRefusal.AmountThere);
        await Assert.That(result.Outcomes[0].Item!.Stock.Amount).IsEqualTo(TwoPounds);
        await Assert.That(result.Pantry).IsEqualTo(Stocked);
    }

    [Test]
    public async Task An_amount_is_taken_when_it_is_the_same_or_the_item_is_out_or_has_none()
    {
        var result = Apply(
            Add("flour", amount: "2 lb"),
            Set(Flour, state: "out"),
            Add("flour", amount: "5 lb"),
            Add("milk", amount: "1 l")
        );

        await Assert
            .That(result.Outcomes.Select(o => o.Status))
            .IsEquivalentTo(
                [
                    PantryBatchStatus.Unchanged,
                    PantryBatchStatus.Changed,
                    PantryBatchStatus.Changed,
                    PantryBatchStatus.Changed,
                ],
                CollectionOrdering.Matching
            );
        await Assert
            .That(PantryRules.FindStock(result.Pantry, Flour)!.Amount)
            .IsEqualTo(Quantity.Exact(5, Unit.Pound));
    }

    [Test]
    public async Task Out_clears_the_date_and_out_with_a_date_keeps_nothing_of_the_entry()
    {
        var cleared = Apply(Set(Milk, state: "out"));
        var refused = Apply(Set(Milk, state: "out", useBy: "2027-01-02"));

        await Assert.That(PantryRules.FindStock(cleared.Pantry, Milk)!.UseBy).IsNull();
        await Assert.That(refused.Outcomes[0].Refusal).IsEqualTo(PantryBatchRefusal.UseByInvalid);
        await Assert.That(refused.Pantry).IsEqualTo(Stocked);
    }

    [Test]
    public async Task A_move_that_cannot_be_made_keeps_nothing_of_its_entry_and_the_others_go_on()
    {
        var made = Apply(Add("milk", "Cupboard"));

        var result = PantryBatch.Apply(
            made.Pantry,
            [Set(Milk, state: "out", location: "Cupboard"), Set(Flour, state: "low")],
            Catalogue,
            Guid.NewGuid
        );

        await Assert.That(result.Outcomes[0].Refusal).IsEqualTo(PantryBatchRefusal.AlreadyThere);
        await Assert
            .That(PantryRules.FindStock(result.Pantry, Milk)!.State)
            .IsEqualTo(StockState.Low);
        await Assert.That(result.Outcomes[1].Status).IsEqualTo(PantryBatchStatus.Changed);
    }

    [Test]
    public async Task Empty_text_clears_an_amount_and_a_date_and_what_is_left_out_stays()
    {
        var result = Apply(Set(Flour, amount: ""), Set(Milk, useBy: ""));

        await Assert.That(PantryRules.FindStock(result.Pantry, Flour)!.Amount).IsNull();
        await Assert.That(PantryRules.FindStock(result.Pantry, Milk)!.UseBy).IsNull();
        await Assert
            .That(PantryRules.FindStock(result.Pantry, Milk)!.State)
            .IsEqualTo(StockState.Low);
    }

    [Test]
    public async Task Removing_takes_the_item_off_and_an_id_that_names_none_removes_nothing()
    {
        var result = Apply(Remove(Milk.ToString()), Remove(Milk.ToString()), Remove("milk"));

        await Assert.That(result.Outcomes[0].Status).IsEqualTo(PantryBatchStatus.Removed);
        await Assert.That(result.Outcomes[0].Item!.Name).IsEqualTo("Milk");
        await Assert.That(result.Outcomes[1].Refusal).IsEqualTo(PantryBatchRefusal.NoSuchItem);
        await Assert.That(result.Outcomes[2].Refusal).IsEqualTo(PantryBatchRefusal.IdInvalid);
        await Assert.That(PantryRules.FindStock(result.Pantry, Milk)).IsNull();
        await Assert.That(result.HasRemoval).IsTrue();
    }

    [Test]
    public async Task An_item_is_answered_as_it_stands_after_the_whole_batch()
    {
        var result = Apply(Set(Milk, state: "out"), Set(Milk, location: "Cupboard"));

        await Assert.That(result.Outcomes[0].Item!.Location).IsEqualTo("Cupboard");
    }

    [Test]
    public async Task Entries_that_change_nothing_leave_no_change()
    {
        var result = Apply(Set(Milk, state: "low"), Add("chili crisp"), Remove("x"));

        await Assert.That(result.HasChange).IsFalse();
        await Assert.That(result.Pantry).IsEqualTo(Stocked);
    }

    [Test]
    [Arguments("name")]
    [Arguments("state")]
    [Arguments("useBy")]
    public async Task A_field_the_action_does_not_take_is_refused(string field)
    {
        var entry = field switch
        {
            "name" => Set(Milk, state: "have") with { Name = "milk" },
            "state" => Remove(Milk.ToString()) with { State = "out" },
            _ => AddLocation("Attic") with { UseBy = "" },
        };

        var result = Apply(entry);

        await Assert.That(result.Outcomes[0].Refusal).IsEqualTo(PantryBatchRefusal.FieldNotTaken);
        await Assert.That(result.Outcomes[0].Field).IsEqualTo(field);
        await Assert.That(result.HasChange).IsFalse();
    }

    [Test]
    public async Task Entries_that_cannot_be_read_are_each_refused_with_a_reason()
    {
        var result = Apply(
            null,
            new PantryBatchEntry(null),
            Add(null),
            Add("milk", foodId: "milk"),
            Add("..."),
            Add(null, foodId: "gold"),
            Set(Milk),
            new PantryBatchEntry(PantryBatchAction.Set, State: "out"),
            Set(Milk, state: "plenty"),
            Set(Milk, amount: "a few"),
            Set(Milk, useBy: "18/12/2026"),
            Set(Milk, useBy: "2101-01-01"),
            AddLocation(null),
            AddLocation(new string('x', 41)),
            AddLocation("FRIDGE")
        );

        await Assert
            .That(result.Outcomes.Select(o => o.Refusal!.Value))
            .IsEquivalentTo(
                [
                    PantryBatchRefusal.EntryMissing,
                    PantryBatchRefusal.ActionUnknown,
                    PantryBatchRefusal.NameOrFoodNeeded,
                    PantryBatchRefusal.NameOrFoodNeeded,
                    PantryBatchRefusal.NameInvalid,
                    PantryBatchRefusal.FoodUnknown,
                    PantryBatchRefusal.NothingToSet,
                    PantryBatchRefusal.IdInvalid,
                    PantryBatchRefusal.StateUnknown,
                    PantryBatchRefusal.AmountInvalid,
                    PantryBatchRefusal.UseByInvalid,
                    PantryBatchRefusal.UseByInvalid,
                    PantryBatchRefusal.LocationNameMissing,
                    PantryBatchRefusal.LocationNameTooLong,
                    PantryBatchRefusal.LocationNameTaken,
                ],
                CollectionOrdering.Matching
            );
        await Assert.That(result.Pantry).IsEqualTo(Stocked);
    }
}
