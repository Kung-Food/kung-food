# 0212: An MCP tool changes, moves and removes planned meals, behind its own permission

Date: 2026-12-27. Area: MCP, planning, accounts. Status: accepted.

## Context

Issue 635, part of epic 21. An assistant could add meals to a week ([ADR 0063](0063-mcp-week-plan-tools.md)), but not change them. "Swap Tuesday and Thursday" or "drop the soup" meant opening the app, which already has the rules ([ADR 0051](0051-week-plan-by-hand.md), [ADR 0053](0053-leftovers-in-the-week-plan.md)).

## Decision

1. **One tool, `update_week_plan`, one command, all or nothing.** It takes `date`, `changes` (a `mealId` with any of `day`, `scale`, `eaterIds`, `note`), `removeMealIds` and `confirm`. What a change leaves out stays. An empty note removes the note. A call names 1 to 21 meals, each once in `changes`; repeating an id in `removeMealIds` does nothing more. It writes the week once.
2. **The rules are judged on the week as the whole call leaves it.** So two meals swap onto full days, and a meal moves with its leftovers. A meal moved to another day goes last there, recipe meals before leftovers, but a meal moved to the day of its own leftovers, which the call does not move elsewhere, goes directly before them. The pure rule is `WeekPlanBatch` (domain), built on `WeekPlanRules`.
3. **A new permission, `ChangePlannedMeals` (16), OAuth scope `plan:edit`.** Members were told that `ChangeWeekPlan` adds meals and does not move or remove them, and tokens already made hold it. No token gains power its member did not choose ([ADR 0062](0062-mcp-shopping-list-changes.md)). The two are independent. On screen the old one is now "Add to the meal plan".
4. **Removing needs `confirm: true`.** Without it nothing changes, the other changes included, and the answer names what would go, leftovers too. Refusals come first, so a person is asked only about a call that would work.
5. **Allergies.** A change that adds an eater allergic to a food in the meal's recipe is refused, as `commit_week_plan` does, for leftovers too. Only the eaters added are checked, so a conflict the plan already had does not stop a move, a scale or taking someone off.
6. **The shopping list is not changed.** The answer marks each removed or rescaled meal that was put on it, and says to read the list and ask the person before changing it. It gives the ids that would set the recipe's amounts again with `add_week_to_shopping_list`: its meals still to cook that week, neither cooked nor skipped, from today by the server's UTC date, which it states. With none, or when the recipe is deleted, it says the items may no longer be needed. It prescribes no change, as it knows the plan and not the list.

"AI proposes, people approve" is met as in [0063](0063-mcp-week-plan-tools.md): by the permission the member gave and the confirmation their client asks. Hints: not read-only, destructive, not idempotent, not open-world.

## Costs accepted

1. `confirm` is a convention the model follows, not a check that a person agreed, as for the shopping list (0062). A removed meal and its note can only be added again by hand.
2. A change without a removal needs no confirmation and keeps no earlier version of the plan.
3. Unreadable values are answered before the week is read, and a full day or misplaced leftovers only once every entry by itself can be made, so a call with several kinds of mistake can need more than one round.
4. A meal cannot move to another week, change its recipe, or change its place within a day.
5. The shopping list can say more or less than the plan until someone acts on the answer.
6. The assistant has to work out the list with the person. An item merges the amounts of every recipe and those typed by hand, adding a week again puts back what was already bought, and the list holds one share for a recipe, whatever the week. In the evening west of UTC, tonight's meal is missing from the ids the answer gives.

## Not chosen

1. **Three single tools** (move, change, remove). A swap onto full days, or a meal with its leftovers, would be refused halfway.
2. **Widening `ChangeWeekPlan`.** Tokens already made would gain the power to remove.
3. **Removal without confirmation.** It loses the meal and its note.
4. **Keeping the shopping list in step.** It would need the list permission too, and the list holds what people have already checked off.
