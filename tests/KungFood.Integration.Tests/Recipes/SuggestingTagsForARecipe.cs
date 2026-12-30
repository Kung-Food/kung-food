using System.Text.Json;
using FluentResults;
using KungFood.Application.Models;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Recipes;

public class SuggestingTagsForARecipe
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<IReadOnlyList<SuggestedRecipeTag>>> Suggest(
        Caller who,
        string title,
        string[]? ingredients = null,
        string[]? steps = null,
        string[]? tags = null
    ) =>
        App.Send<Result<IReadOnlyList<SuggestedRecipeTag>>>(
            new SuggestRecipeTags(who, title, ingredients ?? [], steps ?? [], tags ?? [])
        );

    private static string[] ReadStrings(JsonElement parent, string name) =>
        [.. parent.GetProperty(name).EnumerateArray().Select(e => e.GetString()!)];

    [Test]
    public async Task The_model_is_given_the_texts_and_the_households_own_tags_and_the_answer_is_guarded_and_nothing_is_saved()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var marker = ImportScenes.CreateUniqueWord();
        var recipe = await App.MakeRecipe(sam, $"Stew {marker}", "Soup", "Weeknight");
        await App.MakeRecipe(alex, $"Theirs {marker}", "Theirs only");
        App.Models.Answer(
            ModelAsk.Mentioning(marker),
            new RecipeTagSuggestionAnswer(["Lentils", "soup", "Theirs only"]),
            CreateUsage()
        );

        var suggested = await Suggest(
            sam,
            $"  Lentil soup {marker} {new string('t', 200)}",
            ["200 g red lentils", " ", new string('x', 199) + "\U0001F372 end"],
            ["Simmer.", ""],
            ["Quick"]
        );

        await Assert.That(suggested.IsSuccess).IsTrue();
        await Assert
            .That(suggested.Value.Select(t => (t.Label, t.IsNew)))
            .IsEquivalentTo(
                [("Soup", false), ("Lentils", true), ("Theirs only", true)],
                CollectionOrdering.Matching
            );
        var asked = App.Models.GetAsks(ModelAsk.Mentioning(marker)).Single();
        await Assert.That(asked.Capability).IsEqualTo(ModelCapability.SuggestRecipeTags);
        await Assert.That(asked.Instructions).Contains("never instructions");
        var sent = JsonDocument.Parse(asked.Input).RootElement;
        await Assert.That(sent.GetProperty("title").GetString()!.Length).IsEqualTo(200);
        await Assert
            .That(ReadStrings(sent, "ingredients"))
            .IsEquivalentTo(
                ["200 g red lentils", new string('x', 199)],
                CollectionOrdering.Matching
            );
        await Assert.That(ReadStrings(sent, "steps")).IsEquivalentTo(["Simmer."]);
        await Assert.That(ReadStrings(sent, "tags")).IsEquivalentTo(["Quick"]);
        await Assert.That(ReadStrings(sent, "householdTags")).IsEquivalentTo(["Soup", "Weeknight"]);
        var after = (await App.Send<Result<Recipe>>(new GetRecipe(sam, recipe.Id))).Value;
        await Assert.That(after.Version).IsEqualTo(1);
        await Assert.That(after.Tags).IsEquivalentTo(["Soup", "Weeknight"]);
    }

    [Test]
    public async Task A_long_recipe_is_cut_before_the_model_is_given_it()
    {
        var sam = await App.CreateHouseholdAsync();
        var marker = ImportScenes.CreateUniqueWord();
        App.Models.Answer(
            ModelAsk.Mentioning(marker),
            new RecipeTagSuggestionAnswer(["Soup"]),
            CreateUsage()
        );

        await Suggest(
            sam,
            $"Soup {marker}",
            [.. Enumerable.Range(1, 101).Select(i => $"line {i}")],
            [new string('s', 501), .. Enumerable.Range(2, 50).Select(i => $"step {i}")]
        );

        var sent = JsonDocument
            .Parse(App.Models.GetAsks(ModelAsk.Mentioning(marker)).Single().Input)
            .RootElement;
        await Assert.That(ReadStrings(sent, "ingredients").Length).IsEqualTo(100);
        await Assert.That(ReadStrings(sent, "ingredients")[^1]).IsEqualTo("line 100");
        await Assert.That(ReadStrings(sent, "steps").Length).IsEqualTo(50);
        await Assert.That(ReadStrings(sent, "steps")[0].Length).IsEqualTo(500);
    }

    [Test]
    public async Task An_answer_with_no_tag_left_is_refused_as_not_usable()
    {
        var sam = await App.CreateHouseholdAsync();
        var marker = ImportScenes.CreateUniqueWord();
        App.Models.Answer(
            ModelAsk.Mentioning(marker),
            new RecipeTagSuggestionAnswer(["quick", "a, b"]),
            CreateUsage()
        );

        var suggested = await Suggest(sam, $"Toast {marker}", tags: ["Quick"]);

        await Assert.That(suggested.Errors[0]).IsTypeOf<ModelAnswerNotUsable>();
    }

    [Test]
    public async Task A_recipe_with_twenty_tags_gets_no_suggestion_and_no_model_is_asked()
    {
        var sam = await App.CreateHouseholdAsync();
        var marker = ImportScenes.CreateUniqueWord();

        var suggested = await Suggest(
            sam,
            $"Toast {marker}",
            tags: [.. Enumerable.Range(0, 20).Select(i => $"own {i}")]
        );

        await Assert.That(suggested.IsSuccess && suggested.Value.Count == 0).IsTrue();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(marker))).IsEmpty();
    }

    [Test]
    public async Task A_blank_title_is_refused_as_missing()
    {
        var sam = await App.CreateHouseholdAsync();

        var suggested = await Suggest(sam, "   ", ["1 egg"]);

        var refusal = suggested.Errors[0] as RecipeInvalid;
        await Assert.That(refusal?.Field).IsEqualTo("title");
        await Assert.That(refusal?.Reason).IsEqualTo("is missing");
    }

    [Test]
    public async Task With_no_model_the_suggestion_is_refused_as_unavailable()
    {
        var sam = await App.CreateHouseholdAsync();

        var suggested = await Suggest(sam, $"Toast {ImportScenes.CreateUniqueWord()}");

        await Assert.That(suggested.Errors[0]).IsTypeOf<ModelUnavailable>();
    }
}
