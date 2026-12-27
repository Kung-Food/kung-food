using KungFood.Domain.Planning;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class MealsStillToPutOn
{
    private static WeekPlan MarkShopped(WeekPlan plan, params PlannedMeal[] meals) =>
        WeekPlanRules.MarkAddedToShopping(plan, Noon, meals.ToDictionary(m => m.Id, m => m.Scale));

    [Test]
    public async Task Earlier_cooked_and_skipped_meals_and_meals_that_cook_nothing_do_not_count()
    {
        var earlier = CreateRecipeMeal(GetDayOfWeek(0), "Porridge");
        var cooked = CreateRecipeMeal(GetDayOfWeek(2), "Soup");
        var skipped = CreateRecipeMeal(GetDayOfWeek(3), "Pie");
        var bread = CreateRecipeMeal(GetDayOfWeek(4), "Bread");
        var plan = WeekPlanRules.Skip(
            CreatePlan(
                earlier,
                cooked,
                skipped,
                bread,
                CreateLeftoversMeal(bread, GetDayOfWeek(5)),
                CreateEatingOutMeal(GetDayOfWeek(6))
            ),
            skipped.Id,
            Noon
        )!;

        var fromTuesday = WeekShopping.FindMealsToPutOn(plan, GetDayOfWeek(1), [cooked.Id]);
        var wholeWeek = WeekShopping.FindMealsToPutOn(plan, null, [cooked.Id]);

        await Assert.That(fromTuesday).IsEquivalentTo([bread.Id]);
        await Assert
            .That(wholeWeek)
            .IsEquivalentTo([earlier.Id, bread.Id], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_recipe_with_a_meal_not_on_the_list_brings_all_its_meals_and_one_all_on_it_none()
    {
        var soup = Guid.NewGuid();
        var first = CreateRecipeMeal(GetDayOfWeek(1), "Soup", soup);
        var bread = CreateRecipeMeal(GetDayOfWeek(2), "Bread");
        var second = CreateRecipeMeal(GetDayOfWeek(3), "Soup", soup);
        var plan = MarkShopped(CreatePlan(first, bread, second), first, bread);

        var waiting = WeekShopping.FindMealsToPutOn(plan, null, []);

        await Assert
            .That(waiting)
            .IsEquivalentTo([first.Id, second.Id], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_meal_on_the_list_at_another_scale_is_still_to_put_on()
    {
        var bread = CreateRecipeMeal(GetDayOfWeek(1), "Bread");
        var plan = WeekPlanRules.SetScale(
            MarkShopped(CreatePlan(bread), bread),
            bread.Id,
            new Rational(2)
        )!;

        var waiting = WeekShopping.FindMealsToPutOn(plan, null, []);

        await Assert.That(waiting).IsEquivalentTo([bread.Id]);
    }
}
