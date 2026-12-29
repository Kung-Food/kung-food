# Pantry-aware planning

Phase 3, item 3. [Epic 25](https://github.com/Kung-Food/kung-food/issues/25).

## Built

- The pantry-first setting of Suggest meals and `propose_week_plan`, see [the week planner](2-2-week-planner.md) ([ADR 0083](../../decisions/0083-pantry-first-suggestions.md), issue 337).
- With the pantry-first setting, a food dated from today to the week's Sunday is used up ([ADR 0091](../../decisions/0091-use-by-dates.md), issue 356).
- With the pantry-first setting, the first meal that uses a dated food on or before its date earns week points (6 and 20, at most 3 foods a meal) and says "Uses the chicken thigh by Thursday" ([ADR 0091](../../decisions/0091-use-by-dates.md)).
- With the pantry-first setting, a food is on hand on a night only up to its last date ([ADR 0091](../../decisions/0091-use-by-dates.md)).
- With the pantry-first setting, the best recipes for each food dated within the week stay among a night's candidates ([ADR 0091](../../decisions/0091-use-by-dates.md)).
- The pantry taken off a week's shopping list, see [pantry fit](3-2-pantry-fit.md) ([ADR 0108](../../decisions/0108-leave-the-pantry-off-a-weeks-list.md), issue 392).

## Not built

- Amounts: having a food counts, not how much.
- A default shelf life by food.
- Substitutes.
- A food two meals share counted once.
- Remembering the setting.
- Remembering the box for the week's list.
