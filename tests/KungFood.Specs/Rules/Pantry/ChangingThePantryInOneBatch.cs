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
    [Arguments("none")]
    [Arguments(" NONE ")]
    public async Task The_word_none_clears_an_amount_and_a_date_and_what_is_left_out_stays(
        string none
    )
    {
        var result = Apply(Set(Flour, amount: none), Set(Milk, useBy: none));

        await Assert.That(PantryRules.FindStock(result.Pantry, Flour)!.Amount).IsNull();
        await Assert.That(PantryRules.FindStock(result.Pantry, Milk)!.UseBy).IsNull();
        await Assert
            .That(PantryRules.FindStock(result.Pantry, Milk)!.State)
            .IsEqualTo(StockState.Low);
    }

    [Test]
    public async Task None_is_no_amount_and_no_date_to_add_with()
    {
        var result = Apply(Add("milk", amount: "none"), Add("milk", useBy: "none"));

        await Assert
            .That(result.Outcomes.Select(o => o.Refusal))
            .IsEquivalentTo(
                [
                    (PantryBatchRefusal?)PantryBatchRefusal.AmountInvalid,
                    PantryBatchRefusal.UseByInvalid,
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_blank_value_is_as_if_left_out()
    {
        var result = Apply(
            Set(Flour, state: "have", amount: "", useBy: " ", location: "", foodId: "") with
            {
                Name = "",
                OtherFields = new Dictionary<string, string?>
                {
                    ["quantity"] = " ",
                    ["note"] = null,
                },
            },
            Add("milk", location: " ", state: "", amount: "", useBy: "", foodId: "") with
            {
                Id = " ",
            },
            Remove(Crisp.ToString()) with
            {
                State = "",
                Location = " ",
            },
            Set(Milk, state: "", amount: " ")
        );

        await Assert
            .That(result.Outcomes.Select(o => o.Status))
            .IsEquivalentTo(
                [
                    PantryBatchStatus.Unchanged,
                    PantryBatchStatus.Changed,
                    PantryBatchStatus.Removed,
                    PantryBatchStatus.Refused,
                ],
                CollectionOrdering.Matching
            );
        await Assert.That(result.Outcomes[3].Refusal).IsEqualTo(PantryBatchRefusal.NothingToSet);
        await Assert.That(PantryRules.FindStock(result.Pantry, Flour)!.Amount).IsEqualTo(TwoPounds);
        await Assert.That(PantryRules.FindStock(result.Pantry, Milk)!.UseBy).IsEqualTo(Friday);
    }

    [Test]
    public async Task A_field_no_action_has_refuses_its_entry_by_name_and_the_others_go_on()
    {
        var result = Apply(
            Set(Milk, state: "out") with
            {
                OtherFields = new Dictionary<string, string?> { ["use_by"] = "2027-01-02" },
            },
            Set(Flour, state: "low")
        );

        await Assert.That(result.Outcomes[0].Refusal).IsEqualTo(PantryBatchRefusal.FieldNotTaken);
        await Assert.That(result.Outcomes[0].Field).IsEqualTo("use_by");
        await Assert
            .That(PantryRules.FindStock(result.Pantry, Milk)!.State)
            .IsEqualTo(StockState.Low);
        await Assert.That(result.Outcomes[1].Status).IsEqualTo(PantryBatchStatus.Changed);
    }

    [Test]
    public async Task An_own_item_linked_and_moved_in_one_entry_is_judged_where_it_goes()
    {
        var made = Apply(
            Add("spinach", "Fridge"),
            Add("organic spinach", "Fridge"),
            AddLocation("Freezer"),
            Add("organic spinach", "Freezer")
        );
        var own = made.Outcomes[1].Item!.Stock.Id;
        PantryBatchResult ApplyLink(PantryBatchEntry entry) =>
            PantryBatch.Apply(
                made.Pantry,
                [entry with { FoodId = "spinach" }],
                Catalogue,
                Guid.NewGuid
            );

        var moved = ApplyLink(
            Set(own, state: "low", amount: "500 g", useBy: "2026-12-18", location: "Freezer")
        );
        var stuck = ApplyLink(Set(own, location: "Fridge"));
        var wrong = ApplyLink(Set(own, state: "out", useBy: "2026-12-18", location: "Freezer"));

        var item = moved.Outcomes[0].Item!;
        await Assert.That(item.Location).IsEqualTo("Freezer");
        await Assert
            .That(item.Stock)
            .IsEqualTo(
                new PantryStock(
                    own,
                    "spinach",
                    StockState.Low,
                    Quantity.Exact(500, Unit.Gram),
                    Friday
                )
            );
        await Assert
            .That(moved.Pantry.Locations.Sum(l => l.Stock.Count))
            .IsEqualTo(made.Pantry.Locations.Sum(l => l.Stock.Count));
        await Assert.That(stuck.Outcomes[0].Refusal).IsEqualTo(PantryBatchRefusal.AlreadyThere);
        await Assert.That(wrong.Outcomes[0].Refusal).IsEqualTo(PantryBatchRefusal.UseByInvalid);
        await Assert.That(wrong.Pantry).IsEqualTo(made.Pantry);
    }

    [Test]
    public async Task An_own_item_is_not_linked_and_moved_to_where_the_food_already_is()
    {
        var made = Apply(
            Add("spinach", "Fridge"),
            Add("organic spinach", "Cupboard", state: "low", amount: "500 g", useBy: "2026-12-18")
        );
        var own = made.Outcomes[1].Item!.Stock;
        PantryBatchResult ApplyLink(string location) =>
            PantryBatch.Apply(
                made.Pantry,
                [Set(own.Id, foodId: "spinach", location: location)],
                Catalogue,
                Guid.NewGuid
            );

        var refused = ApplyLink("Fridge");
        var stays = ApplyLink("Cupboard");

        await Assert.That(refused.Outcomes[0].Refusal).IsEqualTo(PantryBatchRefusal.AlreadyThere);
        await Assert.That(refused.Pantry).IsEqualTo(made.Pantry);
        await Assert
            .That(stays.Pantry.Locations.SelectMany(l => l.Stock).Where(s => s.Id == own.Id))
            .IsEquivalentTo([own with { FoodId = "spinach", OwnName = null }]);
    }

    [Test]
    public async Task The_offered_food_is_known_to_be_there_as_the_whole_batch_leaves_the_location()
    {
        var there = Apply(Add("organic spinach", "Fridge"), Add("spinach", "Fridge"));
        var elsewhere = Apply(Add("organic spinach", "Fridge"), Add("spinach", "Cupboard"));

        await Assert
            .That(there.Outcomes[0].LooksLikeThere!.Id)
            .IsEqualTo(there.Outcomes[1].Item!.Stock.Id);
        await Assert.That(elsewhere.Outcomes[0].LooksLikeThere).IsNull();
    }

    [Test]
    public async Task No_food_is_offered_for_an_item_the_batch_links_or_removes()
    {
        var made = Apply(Add("organic spinach", "Fridge"));
        var own = made.Outcomes[0].Item!.Stock.Id;
        var ids = new Queue<Guid>([own]);

        var linked = PantryBatch.Apply(
            Stocked,
            [Add("organic spinach", "Fridge"), Set(own, foodId: "spinach")],
            Catalogue,
            ids.Dequeue
        );
        ids.Enqueue(own);
        var removed = PantryBatch.Apply(
            Stocked,
            [Add("organic spinach", "Fridge"), Remove(own.ToString())],
            Catalogue,
            ids.Dequeue
        );

        await Assert.That(linked.Outcomes[0].LooksLike).IsNull();
        await Assert.That(removed.Outcomes[0].LooksLike).IsNull();
    }

    [Test]
    public async Task An_unchanged_item_the_batch_then_removes_is_not_answered_as_it_stood()
    {
        var result = Apply(Set(Milk, state: "low"), Remove(Milk.ToString()));

        await Assert.That(result.Outcomes[0].Status).IsEqualTo(PantryBatchStatus.Unchanged);
        await Assert.That(result.Outcomes[0].Item).IsNull();
    }

    [Test]
    public async Task A_changed_item_the_batch_then_removes_is_answered_as_it_was_changed()
    {
        var result = Apply(Set(Milk, state: "have"), Remove(Milk.ToString()));

        await Assert.That(result.Outcomes[0].Status).IsEqualTo(PantryBatchStatus.Changed);
        await Assert.That(result.Outcomes[0].Item!.Stock.State).IsEqualTo(StockState.Have);
    }

    [Test]
    public async Task Adding_an_item_that_several_locations_have_needs_a_location()
    {
        var made = Apply(Add("milk", "Cupboard"));

        var result = PantryBatch.Apply(made.Pantry, [Add("milk")], Catalogue, Guid.NewGuid);

        await Assert.That(result.Outcomes[0].Refusal).IsEqualTo(PantryBatchRefusal.LocationNeeded);
        await Assert
            .That(result.Outcomes[0].Locations!)
            .IsEquivalentTo(["Fridge", "Cupboard"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Adding_what_is_there_sets_the_state_and_date_given()
    {
        var result = Apply(
            Add("milk", state: "low", useBy: "2027-03-04"),
            Add("flour", state: "low")
        );

        var milk = PantryRules.FindStock(result.Pantry, Milk)!;
        await Assert.That(milk.State).IsEqualTo(StockState.Low);
        await Assert.That(milk.UseBy).IsEqualTo(new DateOnly(2027, 3, 4));
        await Assert
            .That(PantryRules.FindStock(result.Pantry, Flour)!.State)
            .IsEqualTo(StockState.Low);
    }

    [Test]
    public async Task A_low_item_with_an_amount_takes_no_other_amount()
    {
        var result = Apply(Set(Flour, state: "low"), Add("flour", amount: "1 lb"));

        await Assert.That(result.Outcomes[1].Refusal).IsEqualTo(PantryBatchRefusal.AmountThere);
        await Assert.That(PantryRules.FindStock(result.Pantry, Flour)!.Amount).IsEqualTo(TwoPounds);
    }

    [Test]
    public async Task Moving_to_a_location_there_is_not_names_those_there_are()
    {
        var result = Apply(Set(Milk, location: "Attic"));

        await Assert.That(result.Outcomes[0].Refusal).IsEqualTo(PantryBatchRefusal.NoSuchLocation);
        await Assert
            .That(result.Outcomes[0].Locations!)
            .IsEquivalentTo(["Fridge", "Cupboard"], CollectionOrdering.Matching);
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
    [Arguments(PantryBatchAction.Add, "id")]
    [Arguments(PantryBatchAction.Set, "name")]
    [Arguments(PantryBatchAction.Remove, "name")]
    [Arguments(PantryBatchAction.Remove, "foodId")]
    [Arguments(PantryBatchAction.Remove, "location")]
    [Arguments(PantryBatchAction.Remove, "state")]
    [Arguments(PantryBatchAction.Remove, "amount")]
    [Arguments(PantryBatchAction.Remove, "useBy")]
    [Arguments(PantryBatchAction.AddLocation, "name")]
    [Arguments(PantryBatchAction.AddLocation, "foodId")]
    [Arguments(PantryBatchAction.AddLocation, "id")]
    [Arguments(PantryBatchAction.AddLocation, "state")]
    [Arguments(PantryBatchAction.AddLocation, "amount")]
    [Arguments(PantryBatchAction.AddLocation, "useBy")]
    public async Task A_field_the_action_does_not_take_is_refused(
        PantryBatchAction action,
        string field
    )
    {
        var entry = action switch
        {
            PantryBatchAction.Add => Add("milk"),
            PantryBatchAction.Set => Set(Milk, state: "have"),
            PantryBatchAction.Remove => Remove(Milk.ToString()),
            _ => AddLocation("Attic"),
        };
        entry = field switch
        {
            "name" => entry with { Name = "milk" },
            "foodId" => entry with { FoodId = "milk" },
            "id" => entry with { Id = Milk.ToString() },
            "location" => entry with { Location = "Fridge" },
            "state" => entry with { State = "out" },
            "amount" => entry with { Amount = "1" },
            _ => entry with { UseBy = "2027-01-02" },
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
