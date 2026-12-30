using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Recipes;

public class SuggestingTagsForARecipe
{
    private static readonly string[] Household = ["Soup", "Weeknight", "Crème"];

    private static (string, bool)[] Guard(string[] current, params string[] answer) =>
        [
            .. RecipeTagSuggestions
                .GuardAnswer(
                    [.. Household.Select(label => new RecipeTagCount(label, 1))],
                    current,
                    new RecipeTagSuggestionAnswer(answer)
                )
                .Select(t => (t.Label, t.IsNew)),
        ];

    [Test]
    public async Task A_tag_the_household_has_takes_its_spelling_and_a_new_one_is_cleaned_and_marked_new()
    {
        await Assert
            .That(Guard([], "soup", "  Red   lentils ", "CREME"))
            .IsEquivalentTo(
                [("Soup", false), ("Crème", false), ("Red lentils", true)],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_label_that_breaks_a_tags_rules_repeats_another_or_is_on_the_recipe_is_dropped()
    {
        await Assert
            .That(
                Guard(
                    ["SOUP"],
                    "soup",
                    " ",
                    "quick, easy",
                    new string('x', 41),
                    "bell\u0007",
                    "Lentils",
                    "lentils"
                )
            )
            .IsEquivalentTo([("Lentils", true)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Five_are_suggested_at_most_the_households_own_first_and_each_kind_in_answer_order()
    {
        await Assert
            .That(Guard([], "One", "Two", "Three", "Four", "Weeknight", "Five", "Soup"))
            .IsEquivalentTo(
                [
                    ("Weeknight", false),
                    ("Soup", false),
                    ("One", true),
                    ("Two", true),
                    ("Three", true),
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    [Arguments(18, 2)]
    [Arguments(20, 0)]
    [Arguments(21, 0)]
    public async Task No_more_are_suggested_than_the_recipe_has_room_for(int has, int suggested)
    {
        string[] current = [.. Enumerable.Range(0, has).Select(i => $"own {i}")];

        await Assert.That(Guard(current, "One", "Two", "Three").Length).IsEqualTo(suggested);
    }
}
