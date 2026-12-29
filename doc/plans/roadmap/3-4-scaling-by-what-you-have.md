# Scaling by what you have

Phase 3, item 4. [Epic 26](https://github.com/Kung-Food/kung-food/issues/26). Scale by anchor ingredient, weight view, scale modes.

## Built

- "Scale from what you have" on the recipe page and in cook mode: pick one line and say how much of it you have, in any unit of the line's dimension (weight, volume or a count) ([ADR 0106](../../decisions/0106-scale-from-an-ingredient.md), issue 390).
- "Scale from what you have" scales the recipe by the amount you have over the line's amount, exact, and nothing is stored ([ADR 0106](../../decisions/0106-scale-from-an-ingredient.md)).
- A rounding to ¼, ⅓, ½, ⅔, ¾ or a half from 1 to 10 is offered when it is within 10% ([ADR 0106](../../decisions/0106-scale-from-an-ingredient.md)).
- "Scale from what you have" takes a weight for a line written as a count or in cups: Unit gains `count` for a count line, and `oz`, `lb`, `g` and `kg` for a count or volume line ([ADR 0132](../../decisions/0132-count-bridge.md), issue 448).
- With a weight on file for the line (USDA's or the household's) the recipe scales by the amount on hand over it, saying `taking the recipe's amount as ~150 g` ([ADR 0132](../../decisions/0132-count-bridge.md)).
- With no weight on file for the line, the dialog asks what one weighs, nothing stored ([ADR 0132](../../decisions/0132-count-bridge.md)).
- "Scale to your pan" beside "Scale from what you have", on the recipe page and in cook mode, when the steps name a pan size such as "a 9-inch round cake pan" ([ADR 0133](../../decisions/0133-pan-size.md), issue 468).
- The recipe's pan is filled in from the steps and editable, you type yours (`9x13`, `8 in square`, `23 cm round`), and each says how it was read ([ADR 0133](../../decisions/0133-pan-size.md)).
- The recipe scales by your pan's area over the recipe's, exact (π is 355/113), with the same offer to round, nothing stored ([ADR 0133](../../decisions/0133-pan-size.md)).
- Scaling to a pan keeps the oven temperature, with a note to check doneness early ([ADR 0133](../../decisions/0133-pan-size.md)).
- The weight view, see [foods and weights](1-5-foods-and-weights.md) ([ADR 0047](../../decisions/0047-weight-view.md)).
- Each food in the catalogue has a scale mode, shown on the recipe page and in cook mode ([ADR 0129](../../decisions/0129-scale-modes-discrete-and-sublinear.md), issue 441).
- A sublinear food (spices and hot sauce) shows `taste and adjust` after its amount when the recipe is scaled up ([ADR 0129](../../decisions/0129-scale-modes-discrete-and-sublinear.md)).
- A discrete food (eggs, bay leaves, whole spices) shows a count that scales to a fraction as the whole numbers around it: `3 eggs` at ×½ is `1 to 2 eggs` ([ADR 0129](../../decisions/0129-scale-modes-discrete-and-sublinear.md)).
- A line's note says what it is for, and that sets its mode over its food's, on the recipe page, in cook mode and in the shared recipe view, nothing stored ([ADR 0131](../../decisions/0131-fixed-and-to-taste-scale-modes.md), issue 446).
- "For greasing" or "for the pan" is fixed: the amount stays as written with `not scaled` when the recipe is scaled ([ADR 0131](../../decisions/0131-fixed-and-to-taste-scale-modes.md)).
- "For garnish" or "for serving" is to taste: it reads `to taste` when scaled; "more" or "extra" in the note keeps the food's mode ([ADR 0131](../../decisions/0131-fixed-and-to-taste-scale-modes.md)).
- A household corrects what one measure of a food weighs ("1 cup flour weighs 120 g") from the amount in a recipe's weight view, in grams, or goes back to USDA's ([ADR 0130](../../decisions/0130-household-food-weights.md), issue 443).
- A household's weight replaces USDA's in every recipe of that household and no other, and shows with no `~` and no "estimated"; cook mode shows it ([ADR 0130](../../decisions/0130-household-food-weights.md)).
- A household's volume weight replaces every USDA volume weight of the food with the same preparation, a count weight only its own size or piece ([ADR 0130](../../decisions/0130-household-food-weights.md)).
- An implausible household weight is refused ([ADR 0130](../../decisions/0130-household-food-weights.md)).
- The recipe's weight on the API says its `source` and the `basis` it came from ([ADR 0130](../../decisions/0130-household-food-weights.md)).

## Not built

- Weights: a list of the household's weights on `/account`.
- Weights: a weight for a food or measure that has none.
- Weights: correcting from cook mode, the editor or the US and Metric views.
- Weights: household weights in the shopping list, the pantry, the planner and the shared recipe view.
- Weights: sharing corrections between households.
- Weights: ounces in the correction field.
- Weights: a household weight in the export archive.
- Modes: a per-line mode override in the editor.
- Modes: the "or weigh ~75 g" hint beside a discrete range.
- Modes: a curve that reduces sublinear amounts.
- Modes: scale modes in the shopping list, the planner, MCP and the shared recipe view.
- Anchor: remembering or showing which ingredient set the scale.
- Anchor: taking the amount from the pantry.
- Anchor: scaling in the shared recipe view, the planner, the shopping list and MCP.
- Pan: depth.
- Pan: Bundt, tube, ring, muffin, oval and sheet-pan presets.
- Pan: a recipe whose steps name no pan size.
- Pan: a pan stored on the recipe or set in the editor.
- Pan: remembering which pan set the scale.
- Pan: a note beside the recipe's times.
- Pan: rewriting the step text for the new pan.
- Pan: a cook-time number.
- Pan: scaling in the shared recipe view, the planner, the shopping list and MCP.
