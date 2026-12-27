using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;

namespace KungFood.Web.Tests;

/// <summary>
/// The tools of /mcp that read and change the pantry, with nothing behind them: each answer a handler can give is stubbed at the bus
/// (EdgeOnlySite). The rules are tested in KungFood.Specs and what is kept on Postgres, in KungFood.Integration.Tests/Pantry.
/// </summary>
public class McpThePantryOverTheApi
{
    private const string Read = "get_pantry";
    private const string Change = "update_pantry";

    private static readonly Guid Milk = Guid.NewGuid();
    private static readonly Guid Crisp = Guid.NewGuid();

    private static readonly PantryStock MilkStock = new(
        Milk,
        "milk",
        StockState.Low,
        Quantity.Exact(new Rational(3, 2), Unit.Liter),
        new DateOnly(2027, 1, 2)
    );

    private static readonly PantryStock CrispStock = new(
        Crisp,
        null,
        StockState.Out,
        null,
        OwnName: "chili crisp"
    );

    private static PantryView CreatePantry() =>
        new(
            [
                new PantryLocationView(
                    Guid.NewGuid(),
                    "Fridge",
                    [new PantryStockView(MilkStock, "Milk")]
                ),
                new PantryLocationView(
                    Guid.NewGuid(),
                    "Cupboard",
                    [new PantryStockView(CrispStock, "chili crisp")]
                ),
                new PantryLocationView(Guid.NewGuid(), "Freezer", []),
            ],
            4
        );

    private static McpSite CreateSite(out string token)
    {
        var site = new McpSite();
        token = site.IssueToken(AccessTokenPermissions.ChangePantry);
        return site;
    }

    private static void AnswerUpdate(McpSite site, PantryUpdate update) =>
        site.Answer<UpdatePantry>(Result.Ok(update));

    private static PantryBatchOutcome CreateRefusal(
        PantryBatchEntry? entry,
        PantryBatchRefusal refusal,
        string? field = null,
        IReadOnlyList<string>? locations = null,
        PantryBatchItem? item = null
    ) => new(entry, PantryBatchStatus.Refused, item, refusal, field, locations);

    private static Task<McpAnswer> CallChangeAsync(
        McpSite site,
        string token,
        params object?[] changes
    ) => site.CallAsync(token, Change, new { changes });

    [Test]
    public async Task The_tools_are_listed_with_their_hints_and_inputs()
    {
        using var site = CreateSite(out var token);

        var listed = await site.ListToolsAsync(token);

        var tools = listed.Result.GetProperty("tools").EnumerateArray().ToList();
        var read = tools.Single(t => t.GetProperty("name").GetString() == Read);
        var change = tools.Single(t => t.GetProperty("name").GetString() == Change);
        await Assert.That(read.GetProperty("title").GetString()).IsEqualTo("Read the pantry");
        await Assert
            .That(read.GetProperty("annotations").GetProperty("readOnlyHint").GetBoolean())
            .IsTrue();
        await Assert.That(read.GetProperty("inputSchema").ToString()).Contains("\"location\"");
        await Assert.That(change.GetProperty("title").GetString()).IsEqualTo("Change the pantry");
        var hints = change.GetProperty("annotations");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsTrue();
        await Assert.That(hints.GetProperty("idempotentHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsFalse();
        await Assert.That(change.TryGetProperty("outputSchema", out _)).IsTrue();
        var changes = change.GetProperty("inputSchema").GetProperty("properties");
        await Assert.That(changes.TryGetProperty("confirm", out _)).IsTrue();
        var entry = changes.GetProperty("changes").GetProperty("items").GetProperty("properties");
        string[] fields =
        [
            "action",
            "name",
            "foodId",
            "id",
            "location",
            "state",
            "amount",
            "useBy",
        ];
        await Assert.That(entry.EnumerateObject().Select(f => f.Name)).IsEquivalentTo(fields);
        foreach (var field in fields)
        {
            var schema = entry.GetProperty(field);
            await Assert
                .That(schema.GetProperty("type").ToString())
                .Contains("string")
                .Because(field);
            await Assert
                .That(schema.GetProperty("description").GetString()!)
                .IsNotEmpty()
                .Because(field);
        }
        await Assert
            .That(entry.GetProperty("amount").GetProperty("description").GetString()!)
            .Contains("\"none\"");
    }

    [Test]
    public async Task A_token_without_the_pantry_permission_is_not_offered_the_change_and_is_refused_it()
    {
        using var site = new McpSite();
        var token = site.IssueToken(
            AccessTokenRules.AllPermissions & ~AccessTokenPermissions.ChangePantry
        );

        var listed = await site.ListToolsAsync(token);
        var answer = await CallChangeAsync(site, token, new { action = "add", name = "milk" });

        var names = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Select(t => t.GetProperty("name").GetString()!)
            .ToList();
        await Assert.That(names).Contains(Read).And.DoesNotContain(Change);
        var error = answer.Message!.Value.GetProperty("error");
        await Assert.That(error.GetProperty("code").GetInt32()).IsEqualTo(-32600);
        await Assert.That(site.FindSent<UpdatePantry>()).IsEmpty();
    }

    [Test]
    public async Task Any_token_reads_every_location_in_order_with_its_items()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        site.Answer<GetPantry>(Result.Ok(CreatePantry()));

        var answer = await site.CallAsync(token, Read);

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        await Assert
            .That(site.FindSent<GetPantry>().Single().Caller.HouseholdId)
            .IsEqualTo(site.Household);
        var locations = answer.Structured.GetProperty("locations").EnumerateArray().ToList();
        await Assert
            .That(locations.Select(l => l.GetProperty("name").GetString()!))
            .IsEquivalentTo(["Fridge", "Cupboard", "Freezer"], CollectionOrdering.Matching);
        var milk = locations[0].GetProperty("items")[0];
        await Assert.That(milk.GetProperty("id").GetGuid()).IsEqualTo(Milk);
        await Assert.That(milk.GetProperty("foodId").GetString()).IsEqualTo("milk");
        await Assert.That(milk.GetProperty("state").GetString()).IsEqualTo("low");
        await Assert.That(milk.GetProperty("amount").GetString()).IsEqualTo("1 1/2 l");
        await Assert.That(milk.GetProperty("useBy").GetString()).IsEqualTo("2027-01-02");
        var crisp = locations[1].GetProperty("items")[0];
        await Assert
            .That(crisp.TryGetProperty("foodId", out var food) && food.GetString() != null)
            .IsFalse();
        await Assert
            .That(answer.Text)
            .Contains($"Milk: low, 1 1/2 l, use by 2027-01-02 [id {Milk}, foodId milk]")
            .And.Contains($"chili crisp: out [id {Crisp}, own item]")
            .And.Contains("Freezer");
    }

    [Test]
    public async Task A_location_named_in_any_case_is_read_alone_and_an_unknown_one_names_those_there_are()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        site.Answer<GetPantry>(Result.Ok(CreatePantry()));

        var one = await site.CallAsync(token, Read, new { location = " cupboard " });
        var none = await site.CallAsync(token, Read, new { location = "Attic" });

        await Assert
            .That(
                one.Structured.GetProperty("locations")
                    .EnumerateArray()
                    .Select(l => l.GetProperty("name").GetString()!)
            )
            .IsEquivalentTo(["Cupboard"]);
        await Assert.That(none.IsToolError).IsTrue();
        await Assert.That(none.Text).Contains("Attic").And.Contains("Fridge, Cupboard, Freezer");
    }

    [Test]
    public async Task The_entries_are_sent_in_order_as_written_with_the_confirmation()
    {
        using var site = CreateSite(out var token);
        AnswerUpdate(site, new(true, [], [], []));

        await site.CallAsync(
            token,
            Change,
            new
            {
                changes = new object[]
                {
                    new
                    {
                        action = "add",
                        name = "milk",
                        location = "Fridge",
                        state = "low",
                        amount = "1 l",
                        useBy = "2027-01-02",
                    },
                    new
                    {
                        action = "set",
                        id = "x",
                        foodId = "flour",
                        amount = "",
                    },
                    new { action = "remove", id = Milk.ToString() },
                    new { action = "add_location", location = "Attic" },
                },
                confirm = true,
            }
        );
        await CallChangeAsync(site, token, new { action = "add", foodId = "milk" });

        var sent = site.FindSent<UpdatePantry>();
        await Assert.That(sent[0].Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(sent[0].Confirm).IsTrue();
        await Assert
            .That(sent[0].Entries)
            .IsEquivalentTo(
                new PantryBatchEntry?[]
                {
                    new(
                        PantryBatchAction.Add,
                        "milk",
                        Location: "Fridge",
                        State: "low",
                        Amount: "1 l",
                        UseBy: "2027-01-02"
                    ),
                    new(PantryBatchAction.Set, FoodId: "flour", Id: "x", Amount: ""),
                    new(PantryBatchAction.Remove, Id: Milk.ToString()),
                    new(PantryBatchAction.AddLocation, Location: "Attic"),
                },
                CollectionOrdering.Matching
            );
        await Assert.That(sent[1].Confirm).IsFalse();
    }

    [Test]
    public async Task A_number_in_a_text_field_is_sent_as_its_digits()
    {
        using var site = CreateSite(out var token);
        AnswerUpdate(site, new(true, [], [], []));

        var answer = await CallChangeAsync(
            site,
            token,
            new
            {
                action = "add",
                name = 7,
                amount = 6,
            },
            new
            {
                action = "set",
                id = "x",
                amount = 1.50m,
                useBy = 20270102,
            }
        );

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var sent = site.FindSent<UpdatePantry>().Single().Entries;
        await Assert.That(sent[0]!.Name).IsEqualTo("7");
        await Assert.That(sent[0]!.Amount).IsEqualTo("6");
        await Assert.That(sent[1]!.Amount).IsEqualTo("1.50");
        await Assert.That(sent[1]!.UseBy).IsEqualTo("20270102");
    }

    [Test]
    public async Task A_field_named_twice_in_an_entry_counts_as_last_written()
    {
        using var site = CreateSite(out var token);
        AnswerUpdate(site, new(true, [], [], []));
        using var twice = System.Text.Json.JsonDocument.Parse(
            """{"action":"add","name":"milk","amount":1,"amount":2}"""
        );

        var answer = await CallChangeAsync(site, token, twice.RootElement);

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        await Assert.That(site.FindSent<UpdatePantry>().Single().Entries[0]!.Amount).IsEqualTo("2");
    }

    [Test]
    public async Task Fields_no_action_has_are_passed_on_by_name_for_their_entry_to_be_refused()
    {
        using var site = CreateSite(out var token);
        AnswerUpdate(site, new(true, [], [], []));

        await CallChangeAsync(
            site,
            token,
            new
            {
                action = "set",
                id = "x",
                use_by = "2027-01-02",
                quantity = 2,
            },
            new { action = "add", name = "milk" }
        );

        var sent = site.FindSent<UpdatePantry>().Single().Entries;
        await Assert
            .That(sent[0]!.OtherFields!.Select(f => $"{f.Key}={f.Value}"))
            .IsEquivalentTo(["use_by=2027-01-02", "quantity=2"]);
        await Assert.That(sent[1]!.OtherFields).IsNull();
    }

    [Test]
    public async Task An_entry_that_changed_nothing_is_told_as_the_item_now_is()
    {
        using var site = CreateSite(out var token);
        PantryBatchEntry entry = new(PantryBatchAction.Set, Id: Milk.ToString(), State: "low");
        AnswerUpdate(
            site,
            new(
                true,
                [
                    new(
                        entry,
                        PantryBatchStatus.Unchanged,
                        new(MilkStock with { State = StockState.Out }, "Milk", "Fridge")
                    ),
                    new(entry, PantryBatchStatus.Unchanged),
                ],
                [],
                ["Fridge"]
            )
        );

        var answer = await CallChangeAsync(site, token, new { action = "set" });

        await Assert
            .That(answer.Text)
            .Contains("1. set: This entry changed nothing: Milk in Fridge is out, 1 1/2 l")
            .And.Contains("2. set: This entry changed nothing.")
            .And.DoesNotContain("already so");
    }

    [Test]
    public async Task No_link_is_advised_when_the_location_already_has_the_offered_food()
    {
        using var site = CreateSite(out var token);
        var own = new PantryStock(
            Guid.NewGuid(),
            null,
            StockState.Have,
            null,
            OwnName: "organic spinach"
        );
        var there = new PantryStock(Guid.NewGuid(), "spinach", StockState.Out, null);
        AnswerUpdate(
            site,
            new(
                true,
                [
                    new(
                        new(PantryBatchAction.Add, "organic spinach"),
                        PantryBatchStatus.Added,
                        new(own, "organic spinach", "Fridge"),
                        LooksLike: new Food(
                            "spinach",
                            "Spinach",
                            [],
                            FoodCategory.Vegetable,
                            FoodAisle.Produce
                        ),
                        LooksLikeThere: there
                    ),
                ],
                [],
                ["Fridge"]
            )
        );

        var answer = await CallChangeAsync(site, token, new { action = "add" });

        await Assert
            .That(answer.Text)
            .Contains(
                $"Fridge already lists Spinach (out, id {there.Id}); if they are the same thing, ask how much there is now, set that item to it, then remove this one."
            )
            .And.DoesNotContain("foodId");
        var result = answer.Structured.GetProperty("results")[0];
        await Assert
            .That(
                result.TryGetProperty("looksLike", out var offered)
                    && offered.ValueKind != System.Text.Json.JsonValueKind.Null
            )
            .IsFalse();
    }

    [Test]
    public async Task What_each_entry_became_is_answered_with_the_item_and_the_locations()
    {
        using var site = CreateSite(out var token);
        var added = new PantryStock(
            Guid.NewGuid(),
            null,
            StockState.Have,
            null,
            OwnName: "organic spinach"
        );
        AnswerUpdate(
            site,
            new(
                true,
                [
                    new(
                        new(PantryBatchAction.Add, "organic spinach"),
                        PantryBatchStatus.Added,
                        new(added, "organic spinach", "Fridge"),
                        LooksLike: new Food(
                            "spinach",
                            "Spinach",
                            [],
                            FoodCategory.Vegetable,
                            FoodAisle.Produce
                        )
                    ),
                    new(
                        new(PantryBatchAction.Set, Id: Milk.ToString()),
                        PantryBatchStatus.Changed,
                        new(MilkStock, "Milk", "Fridge")
                    ),
                    new(
                        new(PantryBatchAction.Set, Id: Crisp.ToString()),
                        PantryBatchStatus.Unchanged,
                        new(CrispStock, "chili crisp", "Cupboard")
                    ),
                    new(
                        new(PantryBatchAction.Remove, Id: Milk.ToString()),
                        PantryBatchStatus.Removed,
                        new(MilkStock, "Milk", "Fridge")
                    ),
                    new(
                        new(PantryBatchAction.AddLocation, Location: " Attic "),
                        PantryBatchStatus.LocationAdded
                    ),
                ],
                [],
                ["Fridge", "Attic"]
            )
        );

        var answer = await CallChangeAsync(site, token, new { action = "add", name = "x" });

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var structured = answer.Structured;
        await Assert.That(structured.GetProperty("changed").GetBoolean()).IsTrue();
        await Assert.That(structured.GetProperty("needsConfirmation").GetBoolean()).IsFalse();
        var results = structured.GetProperty("results").EnumerateArray().ToList();
        await Assert
            .That(results.Select(r => r.GetProperty("result").GetString()!))
            .IsEquivalentTo(
                ["added", "changed", "unchanged", "removed", "added"],
                CollectionOrdering.Matching
            );
        await Assert
            .That(results.Select(r => r.GetProperty("action").GetString()!))
            .IsEquivalentTo(
                ["add", "set", "set", "remove", "add_location"],
                CollectionOrdering.Matching
            );
        await Assert
            .That(results[0].GetProperty("item").GetProperty("id").GetGuid())
            .IsEqualTo(added.Id);
        await Assert
            .That(results[0].GetProperty("looksLike").GetProperty("foodId").GetString())
            .IsEqualTo("spinach");
        await Assert.That(results[1].GetProperty("location").GetString()).IsEqualTo("Fridge");
        await Assert
            .That(answer.Text)
            .Contains("1. add: Added organic spinach to Fridge: have.")
            .And.Contains("Spinach (foodId spinach)")
            .And.Contains("2. set: Changed Milk in Fridge: low, 1 1/2 l, use by 2027-01-02.")
            .And.Contains("3. set: This entry changed nothing: chili crisp in Cupboard is out.")
            .And.Contains("4. remove: Removed Milk from Fridge.")
            .And.Contains("5. add_location: Added the location Attic.")
            .And.Contains("Locations: Fridge, Attic.");
    }

    [Test]
    public async Task Each_refusal_is_said_in_words_that_tell_what_to_do()
    {
        using var site = CreateSite(out var token);
        PantryBatchEntry add = new(PantryBatchAction.Add, "milk", Location: "Attic");
        PantryBatchEntry set = new(
            PantryBatchAction.Set,
            Id: "nine",
            State: "plenty",
            Amount: "a few",
            FoodId: "gold"
        );
        (PantryBatchOutcome Outcome, string Words)[] cases =
        [
            (CreateRefusal(null, PantryBatchRefusal.EntryMissing), "there was no entry"),
            (
                CreateRefusal(new(null), PantryBatchRefusal.ActionUnknown),
                "add, set, remove or add_location"
            ),
            (CreateRefusal(add, PantryBatchRefusal.FieldNotTaken, "id"), "add does not take id"),
            (CreateRefusal(add, PantryBatchRefusal.NameOrFoodNeeded), "a name or a foodId"),
            (CreateRefusal(add, PantryBatchRefusal.NameInvalid), "1 to 100 characters"),
            (
                CreateRefusal(set, PantryBatchRefusal.FoodUnknown),
                "\"gold\" is not a food of the catalogue; use a foodId that get_pantry or an answer gave"
            ),
            (
                CreateRefusal(
                    new(PantryBatchAction.Add, FoodId: "gold"),
                    PantryBatchRefusal.FoodUnknown
                ),
                "add the item by its name"
            ),
            (CreateRefusal(set, PantryBatchRefusal.IdInvalid), "\"nine\" is not an item id"),
            (
                CreateRefusal(new(PantryBatchAction.Remove), PantryBatchRefusal.IdInvalid),
                "needs the item's id"
            ),
            (CreateRefusal(set, PantryBatchRefusal.NoSuchItem), "no item with id nine"),
            (CreateRefusal(set, PantryBatchRefusal.NothingToSet), "at least one of"),
            (CreateRefusal(set, PantryBatchRefusal.StateUnknown), "\"plenty\" is not a state"),
            (
                CreateRefusal(set, PantryBatchRefusal.AmountInvalid),
                "\"a few\" is not an amount that can be kept: a number above 0"
            ),
            (CreateRefusal(set, PantryBatchRefusal.AmountInvalid), "at most 9 digits"),
            (CreateRefusal(set, PantryBatchRefusal.UseByInvalid), "yyyy-MM-dd"),
            (
                CreateRefusal(
                    add,
                    PantryBatchRefusal.LocationNeeded,
                    locations: ["Fridge", "Cupboard"]
                ),
                "name a location: Fridge, Cupboard"
            ),
            (CreateRefusal(add, PantryBatchRefusal.LocationNeeded, locations: []), "add_location"),
            (
                CreateRefusal(add, PantryBatchRefusal.NoSuchLocation, locations: ["Fridge"]),
                "no location \"Attic\"; it has Fridge"
            ),
            (CreateRefusal(add, PantryBatchRefusal.LocationNameMissing), "needs a location name"),
            (CreateRefusal(add, PantryBatchRefusal.LocationNameTooLong), "40 characters"),
            (CreateRefusal(add, PantryBatchRefusal.LocationNameTaken), "already has the location"),
            (CreateRefusal(set, PantryBatchRefusal.AlreadyThere), "already has that food"),
            (
                CreateRefusal(
                    add,
                    PantryBatchRefusal.AmountThere,
                    item: new(MilkStock, "Milk", "Fridge")
                ),
                "Milk in Fridge already had 1 1/2 l"
            ),
            (CreateRefusal(set, PantryBatchRefusal.NotAnOwnItem), "only an own item"),
        ];
        AnswerUpdate(site, new(true, [.. cases.Select(c => c.Outcome)], [], ["Fridge"]));

        var answer = await CallChangeAsync(site, token, new { action = "add", name = "x" });

        var results = answer.Structured.GetProperty("results").EnumerateArray().ToList();
        await Assert.That(answer.Structured.GetProperty("changed").GetBoolean()).IsFalse();
        for (var at = 0; at < cases.Length; at++)
        {
            await Assert.That(results[at].GetProperty("result").GetString()).IsEqualTo("refused");
            await Assert
                .That(results[at].GetProperty("message").GetString())
                .Contains(cases[at].Words);
        }
        await Assert.That(answer.Text).Contains("Nothing in the pantry changed.");
    }

    [Test]
    public async Task A_call_held_for_confirmation_names_what_would_go_and_what_would_be_refused()
    {
        using var site = CreateSite(out var token);
        AnswerUpdate(
            site,
            new(
                false,
                [
                    new(
                        new(PantryBatchAction.Remove, Id: Milk.ToString()),
                        PantryBatchStatus.Removed,
                        new(MilkStock, "Milk", "Fridge")
                    ),
                    CreateRefusal(
                        new(PantryBatchAction.Remove, Id: "nine"),
                        PantryBatchRefusal.IdInvalid
                    ),
                ],
                [new(MilkStock, "Milk", "Fridge")],
                ["Fridge"]
            )
        );

        var answer = await CallChangeAsync(site, token, new { action = "remove", id = "x" });

        var structured = answer.Structured;
        await Assert.That(structured.GetProperty("changed").GetBoolean()).IsFalse();
        await Assert.That(structured.GetProperty("needsConfirmation").GetBoolean()).IsTrue();
        await Assert
            .That(structured.GetProperty("wouldRemove")[0].GetProperty("id").GetGuid())
            .IsEqualTo(Milk);
        var results = structured.GetProperty("results").EnumerateArray().ToList();
        await Assert
            .That(results.Select(r => r.GetProperty("position").GetInt32()))
            .IsEquivalentTo([2]);
        await Assert
            .That(answer.Text)
            .Contains("Nothing was changed")
            .And.Contains($"Milk from Fridge [id {Milk}]")
            .And.Contains("2. remove: Refused")
            .And.Contains("confirm true");
    }

    [Test]
    public async Task No_changes_a_null_entry_and_unreadable_values_never_fail_the_server()
    {
        using var site = CreateSite(out var token);
        site.Answer<UpdatePantry>(
            u => u.Entries.Count == 0,
            Result.Fail<PantryUpdate>(new PantryBatchSizeInvalid())
        );
        site.Answer<UpdatePantry>(
            u => u.Entries.Count > 0,
            Result.Ok(new PantryUpdate(true, [], [], []))
        );

        var none = await site.CallAsync(token, Change, new { changes = (object?)null });
        var odd = await CallChangeAsync(site, token, null, new { action = "eat" });
        var flag = await CallChangeAsync(
            site,
            token,
            new
            {
                action = "add",
                name = "eggs",
                amount = true,
            }
        );

        await Assert.That(none.IsToolError).IsTrue().Because(none.Body);
        await Assert.That(none.Text).Contains("1 to 100 entries");
        await Assert.That(odd.IsToolError).IsFalse().Because(odd.Body);
        await Assert
            .That(site.FindSent<UpdatePantry>()[1].Entries)
            .IsEquivalentTo(
                new PantryBatchEntry?[] { null, new(null) },
                CollectionOrdering.Matching
            );
        await Assert.That(flag.IsToolError).IsTrue().Because(flag.Body);
        await Assert.That(site.FindSent<UpdatePantry>().Count).IsEqualTo(2);
    }
}
