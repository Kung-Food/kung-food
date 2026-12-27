using System.Text.Json;
using FluentResults;
using KungFood.Application.Planning;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Planning;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>
/// The tools of /mcp that put a week on the shopping list and nothing behind them: each answer a handler can give is stubbed at the bus
/// (EdgeOnlySite). Which meals go on and what they add are tested on Postgres, in KungFood.Integration.Tests/Planning.
/// </summary>
public class McpPuttingAWeekOnTheShoppingListOverTheApi
{
    private const string Add = "add_week_to_shopping_list";
    private const string Preview = "preview_week_shopping";

    private static readonly DateOnly Monday = WeekPlanRules.GetMonday(new DateOnly(2090, 6, 4));

    private static string FormatDay(int fromMonday) =>
        Monday.AddDays(fromMonday).ToString("yyyy-MM-dd");

    private static ShoppingAmount CreateCups(long count, bool estimate = false) =>
        new([Quantity.Exact(new Rational(count), Unit.Cup)], estimate);

    private static ShoppingListView CreateList(params ShoppingContribution[] contributions) =>
        new(
            [
                new ShoppingAisle(
                    FoodAisle.Produce,
                    [
                        new ShoppingItemView(
                            new ShoppingItem(
                                Guid.NewGuid(),
                                null,
                                "Leek",
                                false,
                                McpRecipeFixtures.Day,
                                contributions
                            ),
                            CreateCups(2)
                        ),
                    ]
                ),
            ],
            4
        );

    private static WeekAddedToShoppingList CreateAdded(
        IReadOnlyList<WeekRecipeToShop> recipes,
        IReadOnlyList<Guid> replaced,
        params LeftOutFood[] leftOut
    ) => new(recipes, replaced, CreateList(), new WeekPlanView(Monday, [], [], null), leftOut);

    private static WeekShoppingPreview CreatePreview(
        IReadOnlyList<WeekRecipeToShop> recipes,
        IReadOnlyList<Guid> replaced,
        IReadOnlyList<ThingsToBuyAisle> things,
        params LeftOutFood[] leftOut
    ) => new(CreateList(), [], [], things, true, leftOut, recipes, replaced);

    private static void AnswerBoth(McpSite site)
    {
        site.Answer<AddWeekToShoppingList>(Result.Ok(CreateAdded([], [])));
        site.Answer<PreviewWeekOnShoppingList>(Result.Ok(CreatePreview([], [], [])));
    }

    [Test]
    [Arguments(Preview, "See what a week needs", true, false, true)]
    [Arguments(Add, "Put a week on the shopping list", false, true, false)]
    public async Task Each_tool_is_listed_with_its_hints_and_inputs(
        string name,
        string title,
        bool readOnly,
        bool destructive,
        bool idempotent
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);

        var listed = await site.ListToolsAsync(token);

        var tool = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == name);
        var hints = tool.GetProperty("annotations");
        await Assert.That(tool.GetProperty("title").GetString()).IsEqualTo(title);
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsEqualTo(readOnly);
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsEqualTo(destructive);
        await Assert.That(hints.GetProperty("idempotentHint").GetBoolean()).IsEqualTo(idempotent);
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsFalse();
        await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue();
        var input = tool.GetProperty("inputSchema").ToString();
        await Assert
            .That(input)
            .Contains("\"date\"")
            .And.Contains("\"mealIds\"")
            .And.Contains("\"leaveOutPantry\"");
    }

    [Test]
    public async Task Each_tool_sends_the_monday_of_the_date_today_and_the_meals_as_named_or_not()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);
        AnswerBoth(site);
        var meal = Guid.NewGuid();
        object[] calls =
        [
            new { date = FormatDay(3) },
            new
            {
                date = FormatDay(3),
                mealIds = new[] { meal.ToString() },
                leaveOutPantry = false,
            },
        ];

        var before = DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var call in calls)
        {
            await site.CallAsync(token, Add, call);
            await site.CallAsync(token, Preview, call);
        }
        var after = DateOnly.FromDateTime(DateTime.UtcNow);

        var added = site.FindSent<AddWeekToShoppingList>();
        var previewed = site.FindSent<PreviewWeekOnShoppingList>();
        await Assert.That(added.Count).IsEqualTo(2);
        await Assert.That(previewed.Count).IsEqualTo(2);
        foreach (
            var (caller, monday, from) in added
                .Select(c => (c.Caller, c.Monday, c.From))
                .Concat(previewed.Select(q => (q.Caller, q.Monday, q.From)))
        )
        {
            await Assert.That(caller.HouseholdId).IsEqualTo(site.Household);
            await Assert.That(monday).IsEqualTo(Monday);
            await Assert.That(from!.Value).IsGreaterThanOrEqualTo(before);
            await Assert.That(from.Value).IsLessThanOrEqualTo(after);
        }
        await Assert.That(added[0].MealIds).IsNull();
        await Assert.That(previewed[0].MealIds).IsNull();
        await Assert.That(added[1].MealIds!).IsEquivalentTo([meal]);
        await Assert.That(previewed[1].MealIds!).IsEquivalentTo([meal]);
        await Assert.That(added[0].LeaveOutPantry).IsTrue();
        await Assert.That(previewed[0].LeaveOutPantry).IsTrue();
        await Assert.That(added[1].LeaveOutPantry).IsFalse();
        await Assert.That(previewed[1].LeaveOutPantry).IsFalse();
        await Assert.That(added[0].LeftOut).IsNull();
        await Assert.That(previewed[0].RecipeId).IsNull();
    }

    [Test]
    public async Task The_add_answers_the_recipes_put_on_what_was_left_off_and_the_list()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);
        var dal = Guid.NewGuid();
        var soup = Guid.NewGuid();
        site.Answer<AddWeekToShoppingList>(
            Result.Ok(
                CreateAdded(
                    [
                        new WeekRecipeToShop(
                            dal,
                            "Dal",
                            new Rational(3, 2),
                            [Monday.AddDays(1), Monday.AddDays(3)],
                            []
                        ),
                        new WeekRecipeToShop(soup, "Soup", Rational.One, [Monday.AddDays(4)], []),
                    ],
                    [soup],
                    new LeftOutFood("Rice", true),
                    new LeftOutFood("Eggs", false)
                ) with
                {
                    List = CreateList(
                        new ShoppingContribution(
                            Guid.NewGuid(),
                            dal,
                            "Dal",
                            "2 cups leek",
                            Quantity.Exact(new Rational(2), Unit.Cup),
                            Rational.One
                        )
                    ),
                }
            )
        );

        var answer = await site.CallAsync(token, Add, new { date = FormatDay(0) });

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var output = answer.Structured;
        await Assert.That(output.GetProperty("changed").GetBoolean()).IsTrue();
        await Assert.That(output.GetProperty("week").GetString()).IsEqualTo(FormatDay(0));
        var recipes = output.GetProperty("recipes").EnumerateArray().ToList();
        await Assert.That(recipes[0].GetProperty("recipeId").GetGuid()).IsEqualTo(dal);
        await Assert.That(recipes[0].GetProperty("title").GetString()).IsEqualTo("Dal");
        await Assert.That(recipes[0].GetProperty("scale").GetString()).IsEqualTo("3/2");
        await Assert
            .That(recipes[0].GetProperty("days").EnumerateArray().Select(d => d.GetString()!))
            .IsEquivalentTo([FormatDay(1), FormatDay(3)]);
        await Assert.That(recipes[0].GetProperty("replaced").GetBoolean()).IsFalse();
        await Assert.That(recipes[1].GetProperty("replaced").GetBoolean()).IsTrue();
        var rice = output.GetProperty("leftOffInPantry")[0];
        await Assert.That(rice.GetProperty("name").GetString()).IsEqualTo("Rice");
        await Assert.That(rice.GetProperty("low").GetBoolean()).IsTrue();
        await Assert
            .That(output.GetProperty("list").GetProperty("itemCount").GetInt32())
            .IsEqualTo(1);
        await Assert
            .That(answer.Text)
            .Contains($"Put 2 recipes of the week of {FormatDay(0)} on the shopping list:")
            .And.Contains($"Dal (id {dal}); scale 3/2; Tuesday {FormatDay(1)}, Thursday")
            .And.Contains($"Soup (id {soup}); Friday {FormatDay(4)}; replaced what the list had")
            .And.Contains("Left off, in the pantry: Rice (low), Eggs.")
            .And.Contains("Shopping list: 1 item")
            .And.Contains("Leek: 2 cups (for Dal)")
            .And.DoesNotContain("They needed nothing");
    }

    [Test]
    public async Task The_preview_answers_the_recipes_the_things_by_aisle_and_what_was_left_off()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var dal = Guid.NewGuid();
        site.Answer<PreviewWeekOnShoppingList>(
            Result.Ok(
                CreatePreview(
                    [new WeekRecipeToShop(dal, "Dal", Rational.One, [Monday.AddDays(1)], [])],
                    [dal],
                    [
                        new ThingsToBuyAisle(
                            FoodAisle.Produce,
                            [new ThingToBuy("Leek", "leek", CreateCups(2, true), [])]
                        ),
                        new ThingsToBuyAisle(
                            null,
                            [new ThingToBuy("zorblax", null, new ShoppingAmount([], false), [])]
                        ),
                    ],
                    new LeftOutFood("Rice", false)
                )
            )
        );

        var answer = await site.CallAsync(token, Preview, new { date = FormatDay(2) });

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var output = answer.Structured;
        await Assert.That(output.GetProperty("week").GetString()).IsEqualTo(FormatDay(0));
        var recipe = output.GetProperty("recipes")[0];
        await Assert.That(recipe.GetProperty("replaced").GetBoolean()).IsTrue();
        var aisles = output.GetProperty("aisles").EnumerateArray().ToList();
        await Assert.That(aisles[0].GetProperty("aisle").GetString()).IsEqualTo("Produce");
        var leek = aisles[0].GetProperty("things")[0];
        await Assert.That(leek.GetProperty("name").GetString()).IsEqualTo("Leek");
        await Assert.That(leek.GetProperty("amount").GetString()).StartsWith("~");
        await Assert.That(leek.GetProperty("amountIsEstimate").GetBoolean()).IsTrue();
        await Assert.That(aisles[1].GetProperty("aisle").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert
            .That(aisles[1].GetProperty("things")[0].GetProperty("amount").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
        await Assert
            .That(output.GetProperty("leftOffInPantry")[0].GetProperty("name").GetString())
            .IsEqualTo("Rice");
        await Assert
            .That(answer.Text)
            .Contains($"The week of {FormatDay(0)} would put 1 recipe on the shopping list:")
            .And.Contains("would replace what the list has for it")
            .And.Contains("They need:")
            .And.Contains("Produce:")
            .And.Contains("Other:")
            .And.Contains("~ marks")
            .And.Contains("Left off, in the pantry: Rice.")
            .And.Contains("Nothing was changed.");
    }

    [Test]
    public async Task Each_named_meal_with_no_recipe_to_shop_for_is_named_beside_what_the_others_need()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);
        var dal = Guid.NewGuid();
        var eatingOut = Guid.NewGuid();
        WeekRecipeToShop[] recipes =
        [
            new(Guid.NewGuid(), "Dal", Rational.One, [Monday.AddDays(1)], [dal]),
        ];
        site.Answer<AddWeekToShoppingList>(Result.Ok(CreateAdded(recipes, [])));
        site.Answer<PreviewWeekOnShoppingList>(Result.Ok(CreatePreview(recipes, [], [])));

        foreach (var tool in new[] { Add, Preview })
        {
            var answer = await site.CallAsync(
                token,
                tool,
                new { date = FormatDay(0), mealIds = new[] { dal, eatingOut } }
            );

            await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
            await Assert
                .That(
                    answer
                        .Structured.GetProperty("skippedMealIds")
                        .EnumerateArray()
                        .Select(i => i.GetGuid())
                )
                .IsEquivalentTo([eatingOut]);
            await Assert
                .That(answer.Text)
                .Contains($"Skipped, with no recipe to shop for: meal id {eatingOut}.");
        }
    }

    [Test]
    public async Task An_add_that_puts_no_item_on_says_the_recipes_needed_nothing()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);
        site.Answer<AddWeekToShoppingList>(
            Result.Ok(
                CreateAdded(
                    [new WeekRecipeToShop(Guid.NewGuid(), "Dal", Rational.One, [Monday], [])],
                    [],
                    new LeftOutFood("Rice", false)
                )
            )
        );

        var answer = await site.CallAsync(token, Add, new { date = FormatDay(0) });

        await Assert.That(answer.Text).Contains("They needed nothing to be bought.");
    }

    [Test]
    public async Task Nothing_left_to_put_on_is_an_answer_and_not_an_error()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);
        site.Answer<AddWeekToShoppingList>(
            Result.Fail<WeekAddedToShoppingList>(new NoRecipeMealsToShop())
        );
        site.Answer<PreviewWeekOnShoppingList>(Result.Ok(CreatePreview([], [], [])));

        var added = await site.CallAsync(token, Add, new { date = FormatDay(3) });
        var previewed = await site.CallAsync(token, Preview, new { date = FormatDay(3) });
        var named = await site.CallAsync(
            token,
            Preview,
            new { date = FormatDay(3), mealIds = new[] { Guid.NewGuid() } }
        );

        await Assert.That(added.IsToolError).IsFalse().Because(added.Body);
        await Assert.That(added.Structured.GetProperty("changed").GetBoolean()).IsFalse();
        await Assert.That(added.Structured.GetProperty("week").GetString()).IsEqualTo(FormatDay(0));
        await Assert.That(added.Structured.GetProperty("recipes").GetArrayLength()).IsEqualTo(0);
        await Assert
            .That(added.Text)
            .Contains($"Nothing was changed: no recipe meal of the week of {FormatDay(0)}")
            .And.Contains("mealIds");
        await Assert.That(previewed.IsToolError).IsFalse().Because(previewed.Body);
        await Assert
            .That(previewed.Text)
            .StartsWith($"Nothing to put on: no recipe meal of the week of {FormatDay(0)}");
        await Assert
            .That(named.Text)
            .StartsWith("Nothing to put on: none of those meals is a recipe meal");
    }

    [Test]
    public async Task Each_refusal_is_a_tool_error_that_says_what_to_fix()
    {
        (IError Refusal, string Expected)[] refusals =
        [
            (new WeekInvalid(WeekProblem.OutOfRange), "1900 to 2999"),
            (new NoSuchPlannedMeal(), "use the ids get_week_plan gives for a date in that week"),
            (new NoRecipeMealsToShop(), "None of those meals is a recipe meal"),
        ];

        foreach (var (refusal, expected) in refusals)
        {
            using var site = new McpSite();
            var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);
            site.Answer<AddWeekToShoppingList>(Result.Fail<WeekAddedToShoppingList>(refusal));
            site.Answer<PreviewWeekOnShoppingList>(Result.Fail<WeekShoppingPreview>(refusal));
            var call = new { date = FormatDay(0), mealIds = new[] { Guid.NewGuid().ToString() } };

            var added = await site.CallAsync(token, Add, call);

            await Assert.That(added.IsToolError).IsTrue();
            await Assert.That(added.Text).Contains(expected);
            if (refusal is NoRecipeMealsToShop)
                continue;
            var previewed = await site.CallAsync(token, Preview, call);
            await Assert.That(previewed.IsToolError).IsTrue();
            await Assert.That(previewed.Text).Contains(expected);
        }
    }

    [Test]
    [Arguments(Add)]
    [Arguments(Preview)]
    public async Task A_date_or_a_meal_id_that_cannot_be_read_and_an_empty_mealIds_are_tool_errors_and_send_nothing(
        string tool
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);

        var badDate = await site.CallAsync(token, tool, new { date = "soon" });
        var badMeal = await site.CallAsync(
            token,
            tool,
            new { date = FormatDay(0), mealIds = new[] { "Tuesday's dal" } }
        );
        var noMeals = await site.CallAsync(
            token,
            tool,
            new { date = FormatDay(0), mealIds = Array.Empty<string>() }
        );

        await Assert.That(badDate.IsToolError).IsTrue();
        await Assert.That(badDate.Text).Contains("yyyy-MM-dd");
        await Assert.That(badMeal.IsToolError).IsTrue();
        await Assert
            .That(badMeal.Text)
            .Contains(
                "\"Tuesday's dal\" is not a meal id; use the ids get_week_plan gives. Nothing was changed."
            );
        await Assert.That(noMeals.IsToolError).IsTrue();
        await Assert.That(noMeals.Text).Contains("mealIds is empty");
        await Assert.That(site.FindSent<AddWeekToShoppingList>()).IsEmpty();
        await Assert.That(site.FindSent<PreviewWeekOnShoppingList>()).IsEmpty();
    }

    [Test]
    [Arguments(AccessTokenPermissions.ChangeWeekPlan)]
    [Arguments(AccessTokenPermissions.ReadOnly)]
    public async Task A_token_without_the_shopping_permission_is_refused_the_add_and_nothing_is_sent(
        AccessTokenPermissions permissions
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(permissions);

        var answer = await site.CallAsync(token, Add, new { date = FormatDay(0) });

        var error = answer.Message!.Value.GetProperty("error");
        await Assert.That(error.GetProperty("message").GetString()).Contains("forbidden");
        await Assert.That(site.FindSent<AddWeekToShoppingList>()).IsEmpty();
    }
}
