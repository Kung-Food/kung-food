# 0211: An MCP tool puts a planned week on the shopping list, and another previews it

Date: 2026-12-27. Area: MCP, planning, shopping. Status: accepted.

## Context

Issue 633, part of epic 21. An assistant could add meals to a week ([ADR 0063](0063-mcp-week-plan-tools.md)), but not put their groceries on the list as the app does ([ADR 0052](0052-shopping-list-from-a-week.md), [ADR 0176](0176-the-list-beside-the-week.md)). With `update_shopping_list` it had to read each recipe and type its lines again, and the items did not know their recipes.

## Decision

1. **Two tools send the app's own messages.** `add_week_to_shopping_list` sends `AddWeekToShoppingList` and `preview_week_shopping` sends `PreviewWeekOnShoppingList`. Both take `date`, optional `mealIds` and `leaveOutPantry`. The preview is its own read-only tool, as `validate_week_plan` is beside `commit_week_plan`, so a client does not ask for confirmation to look.
2. **The add needs `ChangeShoppingList` and nothing else.** The shopping list is what a member sees change. The marks on the plan record what is on the list; no meal is added, moved or removed. No new permission: a token already made to change the shopping list can use it.
3. **With no `mealIds`, the meals still to put on.** These are the ones the app's panel ticks: recipe meals from today on, neither cooked nor marked not cooked, of each recipe with such a meal that is not on the list at its present scale. The rule is `WeekShopping.FindMealsToPutOn`, and the two messages take null meal ids for it, as `ProposeWeek.Days` does. Today is the server's UTC date, as for the other tools. An empty `mealIds` is refused, never read as every meal.
4. **Repeating never doubles.** A recipe's share is replaced (0052, point 3). With no `mealIds` a second call finds nothing left, changes nothing and answers `changed: false`, not an error. Named meals are put on again; a named meal with no recipe is skipped, as in the app, and the answer names it.
5. **Hinted destructive, not idempotent.** Replacing a share can uncheck an item, bring back a line left out by hand, or take off one the pantry now covers.
6. **The answer** gives each recipe put on with its summed scale, its days and whether it replaced a share, the foods the pantry kept off, each marked when low, and the list as it now stands. `leaveOutPantry` is true by default, as in the app, and by the app's rules: with food in the pantry, staples are left off too, unnamed ([ADR 0108](0108-leave-the-pantry-off-a-weeks-list.md)). A left-off food the person wants is added with `update_shopping_list`.
7. **The week's meals say if they were put on the list.** `get_week_plan` and `commit_week_plan` answer `putOnShoppingList` for each meal, and give meal ids in their text too, for `mealIds`.

"AI proposes, people approve" is met as in [0063](0063-mcp-week-plan-tools.md): by the permission the member gave and the confirmation their client asks. The amounts are the Kitchen engine's.

## Costs accepted

1. The rule for the meals still to put on is in the domain and in the web app's `weekShopping.ts`. The web app shows its ticks before it asks the server.
2. In the evening west of UTC, the server's day is already tomorrow, so tonight's dinner is not put on unless it is named. The answer gives the days it put on.
3. Naming one of a recipe's two meals leaves only that meal's amount on the list, while the other, if put on before, still counts as put on. The app's panel does the same. The tool's description says to name them all.
4. A misspelt `mealIds` is ignored, as an unknown argument of any tool is, and the call then puts on every meal still to put on. The answer names them.
5. A token that may only change the shopping list writes the marks on the plan.

## Not chosen

1. **Adding to the list inside `commit_week_plan`.** It would need both permissions, and a plan is often agreed before anyone shops.
2. **A `preview` argument on the add.** A client asks before each call of a tool that changes data, a look included, and a token that only reads could not look.
3. **Requiring `mealIds`.** The assistant would have to apply the rule of point 3 itself.
4. **Leaving out single lines.** `get_recipe` gives no line ids; the person can say which items to remove.
