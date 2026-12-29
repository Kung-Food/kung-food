# Sub-recipes

Phase 3, item 7. [Epic 29](https://github.com/Kung-Food/kung-food/issues/29).

## Built

- An ingredient line can name another recipe of the household, from the line's menu in the editor ([ADR 0115](../../decisions/0115-an-ingredient-line-links-to-a-recipe.md), issue 411).
- A line's link to a recipe shows on the recipe page, is in history and is kept by a shared cookbook's editors ([ADR 0115](../../decisions/0115-an-ingredient-line-links-to-a-recipe.md)).
- The recipe page shows how much of the linked recipe a line asks for (`Recipe: Pizza dough, at ½×`), from the line's amount and the linked recipe's yield, worked out in the Kitchen engine ([ADR 0122](../../decisions/0122-a-linked-recipe-scales-with-its-line.md), issue 427).
- A line's link opens the linked recipe at that scale; a line with an amount and no factor says `Not scaled` ([ADR 0122](../../decisions/0122-a-linked-recipe-scales-with-its-line.md)).
- A line with a factor puts the linked recipe's ingredients on the shopping list, from the recipe page and from the week plan, as the outer recipe's share, and the add dialog says so ([ADR 0123](../../decisions/0123-a-linked-recipes-ingredients-go-on-the-shopping-list.md), issue 429).
- Food warnings on the recipe page and the week plan, Suggest meals and the allergy refusal at accept count the foods of linked recipes at any depth ([ADR 0166](../../decisions/0166-food-warnings-and-the-pantry-follow-a-linked-recipe.md), issue 533).
- "Leave out what the pantry has" leaves out a linked recipe's lines, one level deep as the list goes ([ADR 0166](../../decisions/0166-food-warnings-and-the-pantry-follow-a-linked-recipe.md)).

## Not built

- A linked recipe's ingredients in pantry fit or in the points of Suggest meals.
- Food warnings from links in a shared cookbook's recipe.
- Naming the linked recipe in a warning.
- Opening a linked recipe in cook mode.
- "Used in" on a linked recipe's page.
- Linking while importing.
- Links in the MCP tools and in an archive.
- A guard for two saves that together make a loop.
