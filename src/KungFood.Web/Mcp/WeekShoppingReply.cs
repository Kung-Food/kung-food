using System.Text;
using KungFood.Application.Planning;
using KungFood.Domain.Pantry;
using KungFood.Domain.Shopping;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

/// <summary>What the tools that put a week on the shopping list answer.</summary>
internal static class WeekShoppingReply
{
    public static CallToolResult ReplyWithAdded(
        DateOnly monday,
        IReadOnlyList<Guid> named,
        WeekAddedToShoppingList added
    )
    {
        var output = new WeekShoppingAddOutput(
            true,
            FormatDate(monday),
            BuildRecipes(added.Recipes, added.ReplacedRecipeIds),
            BuildLeftOut(added.LeftOut),
            FindSkippedMeals(named, added.Recipes),
            ShoppingReply.BuildOutput(added.List)
        );
        var text = new StringBuilder();
        text.AppendLine(
            $"Put {FormatRecipeCount(output.Recipes.Count)} of the week of {output.Week} on the shopping list:"
        );
        AppendRecipes(text, added.Recipes, output.Recipes, "replaced what the list had for it");
        if (!HasItemOfAny(added.List, added.Recipes))
            text.AppendLine("They needed nothing to be bought.");
        AppendLeftOut(text, output.LeftOffInPantry);
        AppendSkippedMeals(text, output.SkippedMealIds);
        text.AppendLine();
        text.Append(ShoppingReply.FormatText(output.List!));
        return McpReply.Success(text.ToString(), output);
    }

    public static CallToolResult ReplyWithNothingAdded(DateOnly monday)
    {
        var week = FormatDate(monday);
        return McpReply.Success(
            $"Nothing was changed: no recipe meal of the week of {week} from today on is still to put on the shopping list. To put a meal on again, give its id in mealIds.",
            new WeekShoppingAddOutput(false, week, [], [], [], null)
        );
    }

    /// <summary>Answers a preview of the <paramref name="named"/> meals, or, when null, of those still to put on.</summary>
    public static CallToolResult ReplyWithPreview(
        DateOnly monday,
        IReadOnlyList<Guid>? named,
        WeekShoppingPreview preview
    )
    {
        var output = new WeekShoppingPreviewOutput(
            FormatDate(monday),
            BuildRecipes(preview.Recipes, preview.ReplacedRecipeIds),
            [
                .. preview.Things.Select(a => new WeekShoppingAisleOutput(
                    a.Aisle is { } aisle ? ShoppingReply.SplitPascalCase(aisle.ToString()) : null,
                    [
                        .. a.Things.Select(t => new WeekShoppingThingOutput(
                            t.Text,
                            ShoppingReply.FormatAmount(t.Amount),
                            t.Amount.Estimate
                        )),
                    ]
                )),
            ],
            BuildLeftOut(preview.LeftOut),
            FindSkippedMeals(named ?? [], preview.Recipes)
        );
        return McpReply.Success(FormatPreview(named is not null, preview.Recipes, output), output);
    }

    private static string FormatPreview(
        bool mealsNamed,
        IReadOnlyList<WeekRecipeToShop> recipes,
        WeekShoppingPreviewOutput output
    )
    {
        if (output.Recipes.Count == 0)
            return mealsNamed
                ? "Nothing to put on: none of those meals is a recipe meal whose recipe still exists. Nothing was changed."
                : $"Nothing to put on: no recipe meal of the week of {output.Week} from today on is still to put on the shopping list. To see what a meal would add, give its id in mealIds. Nothing was changed.";

        var text = new StringBuilder();
        text.AppendLine(
            $"The week of {output.Week} would put {FormatRecipeCount(output.Recipes.Count)} on the shopping list:"
        );
        AppendRecipes(text, recipes, output.Recipes, "would replace what the list has for it");
        text.AppendLine(
            output.Aisles.Count == 0 ? "They need nothing to be bought." : "They need:"
        );
        foreach (var aisle in output.Aisles)
        {
            text.AppendLine($"{aisle.Aisle ?? "Other"}:");
            foreach (var thing in aisle.Things)
                text.AppendLine(
                    $"  - {thing.Name}{(thing.Amount is null ? "" : $": {thing.Amount}")}"
                );
        }
        if (output.Aisles.Any(a => a.Things.Any(t => t.AmountIsEstimate)))
            text.AppendLine(
                "~ marks a total estimated from USDA average weights. It is an estimate, not a measured weight."
            );
        AppendLeftOut(text, output.LeftOffInPantry);
        AppendSkippedMeals(text, output.SkippedMealIds);
        text.Append("Nothing was changed.");
        return text.ToString();
    }

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd");

    private static string FormatRecipeCount(int count) =>
        count == 1 ? "1 recipe" : $"{count} recipes";

    private static IReadOnlyList<WeekShoppingRecipeOutput> BuildRecipes(
        IReadOnlyList<WeekRecipeToShop> recipes,
        IReadOnlyList<Guid> replaced
    ) =>
        [
            .. recipes.Select(r => new WeekShoppingRecipeOutput(
                r.RecipeId,
                r.Title,
                r.Scale.ToString(),
                [.. r.Days.Select(FormatDate)],
                replaced.Contains(r.RecipeId)
            )),
        ];

    private static IReadOnlyList<LeftOutFoodOutput> BuildLeftOut(
        IReadOnlyList<LeftOutFood> foods
    ) => [.. foods.Select(f => new LeftOutFoodOutput(f.Name, f.Low))];

    private static void AppendRecipes(
        StringBuilder text,
        IReadOnlyList<WeekRecipeToShop> recipes,
        IReadOnlyList<WeekShoppingRecipeOutput> outputs,
        string replacedWords
    )
    {
        foreach (var (recipe, output) in recipes.Zip(outputs))
            text.AppendLine(
                $"  - {output.Title} (id {output.RecipeId}){(output.Scale == "1" ? "" : $"; scale {output.Scale}")}; "
                    + string.Join(", ", recipe.Days.Select(d => $"{d.DayOfWeek} {FormatDate(d)}"))
                    + (output.Replaced ? $"; {replacedWords}" : "")
            );
    }

    private static IReadOnlyList<Guid> FindSkippedMeals(
        IReadOnlyList<Guid> named,
        IReadOnlyList<WeekRecipeToShop> recipes
    ) => [.. named.Except(recipes.SelectMany(r => r.MealIds))];

    private static bool HasItemOfAny(
        ShoppingListView list,
        IReadOnlyList<WeekRecipeToShop> recipes
    ) =>
        list
            .Aisles.SelectMany(a => a.Items)
            .SelectMany(i => i.Item.Contributions)
            .Any(c => recipes.Any(r => r.RecipeId == c.RecipeId));

    private static void AppendSkippedMeals(StringBuilder text, IReadOnlyList<Guid> meals)
    {
        if (meals.Count > 0)
            text.AppendLine(
                $"Skipped, with no recipe to shop for: {string.Join(", ", meals.Select(m => $"meal id {m}"))}."
            );
    }

    private static void AppendLeftOut(StringBuilder text, IReadOnlyList<LeftOutFoodOutput> foods)
    {
        if (foods.Count > 0)
            text.AppendLine(
                $"Left off, in the pantry: {string.Join(", ", foods.Select(f => f.Low ? $"{f.Name} (low)" : f.Name))}."
            );
    }
}
