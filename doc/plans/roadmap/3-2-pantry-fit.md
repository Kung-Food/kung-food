# Pantry fit

Phase 3, item 2. [Epic 24](https://github.com/Kung-Food/kung-food/issues/24). Pantry fit on every recipe, substitutions, "what can I make".

## Built

- Each ingredient line is on hand, to buy, a staple or unrecognised by one rule the planner shares; a staple the pantry lists as out is to buy, in the planner too ([ADR 0090](../../decisions/0090-pantry-fit-on-recipes.md), issue 354).
- Water is a staple ([ADR 0682](../../decisions/0682-water-is-a-staple.md), issue 682).
- `GET /pantry/recipes` and `GET /pantry/recipes/{recipeId}` answer the missing foods and the fit of each line ([ADR 0090](../../decisions/0090-pantry-fit-on-recipes.md)).
- The recipe list has a "Can make now" filter and a "Fewest to buy" order, `sort=pantry` ([ADR 0172](../../decisions/0172-the-recipe-list-shows-verdicts-and-filters-on-the-device.md)).
- Each card says "Nothing to buy", "Buy leek", "5 to buy" or " · 2 to check", and a status says how many recipes need nothing ([ADR 0090](../../decisions/0090-pantry-fit-on-recipes.md)).
- The recipe page shows the words and a mark on each line that is low, to buy, a substitute or to check ([ADR 0173](../../decisions/0173-the-recipe-page-and-how-it-went.md)).
- Add to shopping list starts with only the lines to buy or to check ticked ([ADR 0090](../../decisions/0090-pantry-fit-on-recipes.md)).
- Pantry fit is online only ([ADR 0090](../../decisions/0090-pantry-fit-on-recipes.md)).
- A to-buy line that something on hand can stand in for, by a hand-written table (`substitutes.json`), is marked "Substitute" with its sentences ([ADR 0092](../../decisions/0092-curated-substitutes.md), issue 358).
- A line with a substitute is not missing and is named in `substituted`; a food an eater does not eat is never given ([ADR 0092](../../decisions/0092-curated-substitutes.md)).
- The words on the card and the recipe page add "1 substitute", and the pantry order breaks ties by fewest substitutes ([ADR 0092](../../decisions/0092-curated-substitutes.md)).
- The status says how many of the recipes that need nothing use a substitute, and Add to shopping list does not tick those lines ([ADR 0092](../../decisions/0092-curated-substitutes.md)).
- The planner still counts a substituted food as to buy ([ADR 0092](../../decisions/0092-curated-substitutes.md)).
- A food is due soon when its soonest use-by date from the caller's `today` (required on both endpoints) is in the next 7 days, today counted; each fit gains `useSoon` ([ADR 0093](../../decisions/0093-recipes-by-food-due-soon.md), issue 360).
- The "Use soon" order (`sort=expiring`) orders by the soonest food due and says how many recipes use food due ([ADR 0093](../../decisions/0093-recipes-by-food-due-soon.md)).
- The card and the recipe page say "Use yogurt by Friday" ([ADR 0093](../../decisions/0093-recipes-by-food-due-soon.md)).
- A Sort button beside Filters offers both pantry orders, greyed when the pantry cannot answer ([ADR 0205](../../decisions/0205-the-recipe-list-is-sorted-on-the-device-except-a-search.md), issue 621).
- The Sort button also offers Name A–Z, Name Z–A, Newest added, Recently edited, Not cooked lately, Recently cooked, Best liked and Quickest, and Best match in a search ([ADR 0205](../../decisions/0205-the-recipe-list-is-sorted-on-the-device-except-a-search.md)).
- A search sorted by name, added or edited is sorted by the server before its 200 matches are cut ([ADR 0205](../../decisions/0205-the-recipe-list-is-sorted-on-the-device-except-a-search.md)).
- Recently viewed, the eleventh order: when the signed-in person last opened each recipe on its page or in cook mode, private to them; a view made offline is not kept ([ADR 0207](../../decisions/0207-recently-viewed-is-kept-per-person.md), issue 622).
- The browser remembers the order last chosen for the list between visits ([ADR 0218](../../decisions/0218-the-browser-remembers-the-recipe-lists-order.md), issue 645).
- "Add the week to the shopping list" has a box, ticked, "Leave out what the pantry has", shown when the pantry holds a food that is not out ([ADR 0108](../../decisions/0108-leave-the-pantry-off-a-weeks-list.md), issue 392).
- With "Leave out what the pantry has" ticked the server leaves out each line `JudgeLineFit` says is on hand or a staple, and buys a line only a substitute covers ([ADR 0108](../../decisions/0108-leave-the-pantry-off-a-weeks-list.md)).
- Adding the week to the list answers `leftOut`, the foods on hand it left out, which the dialog names: "Left out, in the pantry: rice (low), eggs, butter." ([ADR 0108](../../decisions/0108-leave-the-pantry-off-a-weeks-list.md)).
- A to-buy line with no usable substitute names up to two similar foods on hand from hand-written groups (`similar-foods.json`), as "Similar: trout" under the food ([ADR 0110](../../decisions/0110-similar-foods.md), issue 362).
- `similar` is on the recipe page's fit only; a food an eater does not eat is never named, and the line stays to buy, missing and ticked ([ADR 0110](../../decisions/0110-similar-foods.md)).
- "Suggest substitutes" on the recipe page asks a model once, when pressed, what on hand could stand in for the lines to buy ([ADR 0113](../../decisions/0113-a-models-substitute-suggestion.md), issue 363).
- "Suggest substitutes" is offered only when a model is configured, the budget is not spent and the device is online ([ADR 0113](../../decisions/0113-a-models-substitute-suggestion.md)).
- The endpoint of "Suggest substitutes" is `POST /pantry/recipes/{recipeId}/suggestions`, the capability `SuggestSubstitutes` ([ADR 0113](../../decisions/0113-a-models-substitute-suggestion.md)).
- Each suggested substitute is of foods on hand that every eater eats, with a short sentence, and passes pure guards in the Domain ([ADR 0113](../../decisions/0113-a-models-substitute-suggestion.md)).
- A suggested substitute replaces "Similar: ..." on its line under the mark "Suggestion" and is kept only while the page is open, so the line stays to buy ([ADR 0113](../../decisions/0113-a-models-substitute-suggestion.md)).
- "Suggest substitutes" was tried twice on a real model, six invented recipes, before and after the instructions changed ([ADR 0113](../../decisions/0113-a-models-substitute-suggestion.md), issue 405).

## Not built

- Orders: following a person's order to another device.
- Orders: view counts, a history of views, or turning views off.
- Orders: a Recently viewed strip on another screen.
- Orders: most cooked and oldest added.
- Orders: sorting a cookbook.
- Orders: paging.
- Orders: an order for the MCP search tool.
- Similar foods on the recipe list, in the planner, cook mode, the shopping list or MCP.
- A household's own groups of similar foods.
- Amounts worked out for the recipe.
- Exact amounts covering the recipe.
- Substitutes in the planner or on the shopping list.
- A household's own substitutes.
- A mark by use-by date on each ingredient line.
- A food past its date as to buy on recipes: the fit counts it on hand.
- An MCP tool.
- Live updates of the marks while a page is open.
- Choosing the staples.
- Marks in cook mode.
