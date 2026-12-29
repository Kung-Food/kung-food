# Foods and weights

Phase 1, item 5. [Epic 14](https://github.com/Kung-Food/kung-food/issues/14). Food master seeded from USDA data.

## Built

- A catalogue of over 600 foods with other names, category and aisle, written for the project, not from USDA ([ADR 0044](../../decisions/0044-food-catalogue.md), issue 192).
- Foods are matched to ingredient lines by code when a recipe is read, and used by search ([ADR 0044](../../decisions/0044-food-catalogue.md)).
- What a cup, a spoon or one of a food weighs, taken from USDA SR Legacy for 257 foods by a script and kept as exact portions ([ADR 0046](../../decisions/0046-food-weights.md), issue 196).
- An estimated weight on each recipe line, worked out when the recipe is read ([ADR 0046](../../decisions/0046-food-weights.md)).
- The weight view: a third choice of units on a recipe and in cook mode that shows grams, estimates marked `~` and said in words ([ADR 0047](../../decisions/0047-weight-view.md), issue 198).
- The API's weight is scaled exactly in the browser ([ADR 0047](../../decisions/0047-weight-view.md)).
- The weight view in grams or in ounces and pounds, by a choice kept on the device (addendum to [ADR 0047](../../decisions/0047-weight-view.md), issue 304).

## Not built

- A TypeScript port of the weighing rules (not needed, [ADR 0047](../../decisions/0047-weight-view.md)).
- A per-user default view.
- Densities as a number.
- Package sizes.
- The form of a food.
- Per-household foods. A household's correction of a weight is built, see [item 4 of Phase 3](3-4-scaling-by-what-you-have.md).
