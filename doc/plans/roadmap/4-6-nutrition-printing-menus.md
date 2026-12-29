# Nutrition, printing and menus

Phase 4, item 6. [Epic 35](https://github.com/Kung-Food/kung-food/issues/35), [epic 501](https://github.com/Kung-Food/kung-food/issues/501) for holiday menus. Nutrition, printable cookbooks, holiday menus.

## Built

- Printable cookbooks: "Print" in the cookbook's menu opens a server-rendered page in a new tab, for the browser's print dialog to print or save as a PDF ([ADR 0151](../../decisions/0151-printing-a-cookbook.md), issue 494).
- A printed cookbook has a title page, a contents list and a page per recipe, the photos optional ([ADR 0151](../../decisions/0151-printing-a-cookbook.md)).
- Printing one recipe: "Print" in the recipe's menu opens such a page with the scale and units the recipe page shows, the photo optional ([ADR 0168](../../decisions/0168-printing-a-recipe.md), issue 539).
- Nutrition per serving: eight USDA nutrients per 100 g for the 257 foods mapped to USDA, made by the food-weights script ([ADR 0153](../../decisions/0153-nutrition-per-serving.md), issue 497).
- Nutrition is added up exactly in Kitchen from each recipe line's stated or estimated weight: the household's own where set, a range at its low end ([ADR 0153](../../decisions/0153-nutrition-per-serving.md)).
- A Nutrition panel on the recipe page shows it per serving or for the whole recipe ([ADR 0153](../../decisions/0153-nutrition-per-serving.md)).
- The Nutrition panel names the lines it did not count, and shows a ≥ where USDA has no value for some ingredient ([ADR 0153](../../decisions/0153-nutrition-per-serving.md)).
- Holiday menus: a menu per special day with a name, a day, a serving time and its recipes at a scale, on their own page under Menus ([ADR 0156](../../decisions/0156-menus-with-a-timeline.md), issue 502).
- A menu's timeline counts back from serving with each recipe's stored total, prep and cook times ([ADR 0156](../../decisions/0156-menus-with-a-timeline.md)).
- How many people a menu is for ([ADR 0190](../../decisions/0190-menus-as-cards-and-bars.md), issue 586).

## Not built

- Menus: the shopping list from a menu.
- Menus: make-ahead steps.
- Menus: reordering dishes.
- Menus: copying a menu.
- Menus: printing.
- Menus: the MCP tools and the archive.
- Menus: live updates and offline.
- Menus: putting a menu on the week plan.
- Menus: timers, step durations and time zones.
- Menus: sharing a menu.
- Nutrition: in cook mode, print, the MCP tools, the shared cookbook page, the planner or shopping.
- Nutrition: nutrients beyond the eight, and % daily values.
- Nutrition: a household's own values.
- Nutrition: a linked sub-recipe.
- Nutrition: foods with no USDA mapping, and Open Food Facts.
- Nutrition: a label in the FDA's visual format.
- Nutrition: scaled totals.
- Printing: a shared cookbook, and the public page's print.
- Printing: a PDF made on the server.
- Printing: page numbers in the contents.
- Printing: choosing recipes or sections.
- Printing: scale, units or weights in a printed cookbook.
- Printing: a cover photo.
- Printing: an MCP tool.
