using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Eaters;
using KungFood.Application.Planning;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.Planning.PlanningScenes;
using Shop = KungFood.Integration.Tests.Shopping.ShoppingScenes;

namespace KungFood.Integration.Tests.Planning;

public class ChangingAWeekInOneCall
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<WeekPlanUpdate>> UpdateRemoving(
        Caller who,
        PlannedMealChange[] changes,
        Guid[] remove,
        bool confirm = false
    ) =>
        App.Send<Result<WeekPlanUpdate>>(
            new UpdateWeekPlan(who, Week, changes, remove, GetDay(2), confirm)
        );

    private Task<Result<WeekPlanUpdate>> Update(Caller who, params PlannedMealChange[] changes) =>
        UpdateRemoving(who, changes, []);

    private async Task<Guid> PlanMealAsync(
        Caller who,
        Recipe recipe,
        int day,
        IReadOnlyList<Guid>? eaters = null,
        string? note = null
    ) =>
        (await App.Plan(who, recipe, GetDay(day), eaters: eaters, note: note))
            .Value.Meals.Last(m => m.Meal.Day == GetDay(day))
            .Meal.Id;

    private async Task<Guid> PlanLeftoversOfAsync(Caller who, Guid source, int day) =>
        (await App.PlanLeftovers(who, source, GetDay(day)))
            .Value.Meals.Last(m => m.Meal.Day == GetDay(day))
            .Meal.Id;

    private async Task<Eater> AddAllergicEaterAsync(Caller who, string name, string food)
    {
        var eater = await App.AddEaterAsync(who, name);
        await App.Send<Result<Eater>>(
            new SetEaterFoods(who, eater.Id, [new(food, FoodExclusionKind.Allergy)])
        );
        return eater;
    }

    private static (Guid, Type)[] GetRefused(Result<WeekPlanUpdate> result) =>
        [
            .. ((PlannedMealChangesRefused)result.Errors[0]).Refusals.Select(r =>
                (r.MealId, r.Error.GetType())
            ),
        ];

    private static PlannedMeal GetMeal(WeekPlanView week, Guid id) =>
        week.Meals.Single(m => m.Meal.Id == id).Meal;

    [Test]
    public async Task What_a_change_leaves_out_stays_and_a_blank_note_removes_the_note()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        var scaled = await PlanMealAsync(sam, dal, 1, [robin.Id], "soak");
        var noted = await PlanMealAsync(sam, dal, 2, [robin.Id], "soak");

        var updated = await Update(sam, new(scaled, Scale: "1.5"), new(noted, Note: " "));

        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert.That(updated.Value.Applied).IsTrue();
        var week = await App.Read(sam);
        var first = GetMeal(week, scaled);
        await Assert.That(first.Scale).IsEqualTo(new Rational(3, 2));
        await Assert.That(first.Note).IsEqualTo("soak");
        var second = GetMeal(week, noted);
        await Assert.That(second.Note).IsNull();
        await Assert.That(GetMeal(updated.Value.Week, scaled).Scale).IsEqualTo(first.Scale);
    }

    [Test]
    public async Task One_change_that_cannot_be_made_keeps_every_other_from_the_week()
    {
        var sam = await App.CreateHouseholdAsync();
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        var first = await PlanMealAsync(sam, dal, 1);
        var second = await PlanMealAsync(sam, dal, 2);

        var updated = await Update(sam, new(first, GetDay(4)), new(second, GetDay(8)));

        await Assert
            .That(GetRefused(updated))
            .IsEquivalentTo([(second, typeof(PlannedPlaceInvalid))]);
        await Assert.That(GetMeal(await App.Read(sam), first).Day).IsEqualTo(GetDay(1));
    }

    [Test]
    public async Task Every_value_that_cannot_be_read_is_refused_together()
    {
        var sam = await App.CreateHouseholdAsync();
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        var scale = await PlanMealAsync(sam, dal, 1);
        var note = await PlanMealAsync(sam, dal, 2);
        var nobody = await PlanMealAsync(sam, dal, 3);
        var stranger = await PlanMealAsync(sam, dal, 4);

        var updated = await Update(
            sam,
            new(scale, Scale: "0"),
            new(note, Note: new string('a', WeekPlanRules.NoteMaxLength + 1)),
            new(nobody, EaterIds: []),
            new(stranger, EaterIds: [Guid.NewGuid()])
        );

        await Assert
            .That(GetRefused(updated))
            .IsEquivalentTo([
                (scale, typeof(PlannedMealScaleInvalid)),
                (note, typeof(PlannedMealNoteTooLong)),
                (nobody, typeof(PlannedMealEatersInvalid)),
                (stranger, typeof(PlannedMealEatersInvalid)),
            ]);
    }

    [Test]
    [Arguments(0)]
    [Arguments(22)]
    public async Task A_call_naming_no_meal_or_more_than_21_is_refused(int count)
    {
        var sam = await App.CreateHouseholdAsync();

        var updated = await UpdateRemoving(
            sam,
            [],
            [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())],
            true
        );

        await Assert.That(updated.HasError<PlannedMealCountInvalid>()).IsTrue();
    }

    [Test]
    public async Task A_removal_without_confirmation_keeps_nothing_and_answers_what_would_go_and_with_it_goes()
    {
        var sam = await App.CreateHouseholdAsync();
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        var soup = await PlanMealAsync(sam, dal, 1);
        var leftovers = await PlanLeftoversOfAsync(sam, soup, 2);
        var other = await PlanMealAsync(sam, dal, 3);
        PlannedMealChange[] changes = [new(other, GetDay(4))];

        var asked = await UpdateRemoving(sam, changes, [soup]);
        var untouched = await App.Read(sam);
        var confirmed = await UpdateRemoving(sam, changes, [soup], true);
        var after = await App.Read(sam);

        await Assert.That(asked.Value.Applied).IsFalse();
        await Assert.That(asked.Value.Meals).IsEmpty();
        await Assert
            .That(asked.Value.WouldRemove.Select(m => m.Id))
            .IsEquivalentTo([soup, leftovers]);
        await Assert.That(untouched.Meals.Count).IsEqualTo(3);
        await Assert.That(GetMeal(untouched, other).Day).IsEqualTo(GetDay(3));
        await Assert.That(confirmed.Value.Applied).IsTrue();
        await Assert.That(after.Meals.Select(m => m.Meal.Id)).IsEquivalentTo([other]);
        await Assert.That(GetMeal(after, other).Day).IsEqualTo(GetDay(4));
        await Assert.That(confirmed.Value.Before.Meals.Count).IsEqualTo(3);
    }

    [Test]
    public async Task A_call_that_cannot_work_is_refused_and_not_asked_about()
    {
        var sam = await App.CreateHouseholdAsync();
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        var soup = await PlanMealAsync(sam, dal, 1);
        var unknown = Guid.NewGuid();

        var updated = await UpdateRemoving(sam, [], [soup, unknown]);

        await Assert
            .That(GetRefused(updated))
            .IsEquivalentTo([(unknown, typeof(NoSuchPlannedMeal))]);
    }

    [Test]
    public async Task A_meal_of_another_household_is_no_meal_of_the_week()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var dal = await App.CreateRecipeAsync(alex, "Dal");
        var theirs = await PlanMealAsync(alex, dal, 1);

        var changed = await Update(sam, new PlannedMealChange(theirs, GetDay(2)));
        var removed = await UpdateRemoving(sam, [], [theirs], true);

        await Assert
            .That(GetRefused(changed))
            .IsEquivalentTo([(theirs, typeof(NoSuchPlannedMeal))]);
        await Assert
            .That(GetRefused(removed))
            .IsEquivalentTo([(theirs, typeof(NoSuchPlannedMeal))]);
        await Assert.That(GetMeal(await App.Read(alex), theirs).Day).IsEqualTo(GetDay(1));
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Adding_an_allergic_eater_to_a_meal_or_its_leftovers_is_refused_and_keeps_nothing(
        bool toLeftovers
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await AddAllergicEaterAsync(sam, "Robin", "peanut");
        var satay = await App.CreateRecipeAsync(sam, "Satay", "1/2 cup peanuts");
        var meal = await PlanMealAsync(sam, satay, 1, [sam.AccountId]);
        var leftovers = await PlanLeftoversOfAsync(sam, meal, 2);
        await App.Change(sam, leftovers, null, null, [sam.AccountId], null);
        var target = toLeftovers ? leftovers : meal;

        var updated = await Update(
            sam,
            new PlannedMealChange(target, EaterIds: [sam.AccountId, robin.Id])
        );

        var refusal = ((PlannedMealChangesRefused)updated.Errors[0]).Refusals.Single();
        await Assert.That(refusal.MealId).IsEqualTo(target);
        var fault = ((PickHasAllergyConflict)refusal.Error).Meal.Faults.Single().Fault;
        await Assert.That(fault.EaterName).IsEqualTo("Robin");
        await Assert.That(fault.FoodName).IsEqualTo("Peanut");
        await Assert
            .That(GetMeal(await App.Read(sam), target).EaterIds)
            .IsEquivalentTo([sam.AccountId]);
    }

    [Test]
    public async Task An_allergy_the_plan_already_had_does_not_stop_a_move_a_scale_or_taking_someone_off()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await AddAllergicEaterAsync(sam, "Robin", "peanut");
        var satay = await App.CreateRecipeAsync(sam, "Satay", "1/2 cup peanuts");
        var moved = await PlanMealAsync(sam, satay, 1, [sam.AccountId, robin.Id]);
        var fewer = await PlanMealAsync(sam, satay, 2, [sam.AccountId, robin.Id]);

        var updated = await Update(
            sam,
            new(moved, GetDay(3), "2", [robin.Id, sam.AccountId]),
            new(fewer, EaterIds: [robin.Id])
        );

        await Assert.That(updated.IsSuccess).IsTrue();
        var week = await App.Read(sam);
        await Assert.That(GetMeal(week, moved).Day).IsEqualTo(GetDay(3));
    }

    [Test]
    public async Task Removing_and_rescaling_a_meal_put_on_the_shopping_list_leaves_the_list_as_it_was()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await App.MakeRecipeWith(
            sam,
            "Bread",
            Shop.CreateLine("2 cups flour", 2, "cup", "flour")
        );
        var soup = await App.MakeRecipeWith(
            sam,
            "Soup",
            Shop.CreateLine("2 lemons", 2, null, "lemon")
        );
        var kept = await PlanMealAsync(sam, bread, 1);
        var gone = await PlanMealAsync(sam, soup, 2);
        await App.Send<Result<WeekAddedToShoppingList>>(
            new AddWeekToShoppingList(sam, Week, [kept, gone], false, [])
        );
        var before = await Shop.GetShoppingListAsync(App, sam);

        var updated = await UpdateRemoving(sam, [new(kept, Scale: "2")], [gone], true);

        await Assert.That(updated.IsSuccess).IsTrue();
        var list = await Shop.GetShoppingListAsync(App, sam);
        await Assert.That(list.Version).IsEqualTo(before.Version);
    }

    [Test]
    public async Task Only_the_meals_still_to_cook_are_named_for_putting_on_the_shopping_list_again()
    {
        var sam = await App.CreateHouseholdAsync();
        var dal = await App.CreateRecipeAsync(sam, "Dal", "2 lemons");
        var past = await PlanMealAsync(sam, dal, 0);
        var rescaled = await PlanMealAsync(sam, dal, 3);
        var cooked = await PlanMealAsync(sam, dal, 4);
        var skipped = await PlanMealAsync(sam, dal, 5);
        var other = await PlanMealAsync(sam, dal, 6);
        await App.Send<Result<WeekAddedToShoppingList>>(
            new AddWeekToShoppingList(
                sam,
                Week,
                [past, rescaled, cooked, skipped, other],
                false,
                []
            )
        );
        var recorded = await App.Send<Result<CookLogEntry>>(
            new RecordCookLogEntry(
                sam,
                dal.Id,
                new CookLogEntryInput(new DateOnly(2026, 12, 8), 1, 1, null, []),
                new PlannedMealReference(Week, cooked)
            )
        );
        var skip = await App.Send<Result<WeekPlanView>>(
            new SetPlannedMealSkipped(sam, Week, skipped, true, GetDay(6))
        );

        await Assert.That(recorded.IsSuccess).IsTrue();
        await Assert.That(skip.IsSuccess).IsTrue();

        var updated = await Update(sam, new PlannedMealChange(rescaled, Scale: "2"));

        await Assert.That(updated.Value.StillToCook[dal.Id]).IsEquivalentTo([rescaled, other]);
    }

    [Test]
    public async Task Values_the_meals_already_have_write_nothing_and_answer_them_unchanged()
    {
        var sam = await App.CreateHouseholdAsync();
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        var first = await PlanMealAsync(sam, dal, 1, [sam.AccountId], "soak");
        var written = await ReadRowVersionsAsync(sam);

        var updated = await Update(
            sam,
            new PlannedMealChange(first, GetDay(1), "1", [sam.AccountId], " soak ")
        );

        await Assert.That(updated.Value.Applied).IsTrue();
        await Assert.That(updated.Value.Meals.Single().IsUnchanged).IsTrue();
        await Assert.That(await ReadRowVersionsAsync(sam)).IsEqualTo(written);
    }

    /// <summary>The transaction that last wrote each of the household's planned meals.</summary>
    private async Task<string> ReadRowVersionsAsync(Caller who)
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        return await Databases.QueryScalarAsync<string>(
            admin,
            "SELECT string_agg(xmin::text, ',' ORDER BY \"Id\") FROM \"PlannedMeals\" WHERE \"HouseholdId\" = @household",
            ("household", who.HouseholdId)
        );
    }
}
