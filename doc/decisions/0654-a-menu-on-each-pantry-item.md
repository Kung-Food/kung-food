# 0654: A menu on each pantry item, with move and copy to another location

Date: 2026-12-29. Area: pantry, web app. Status: accepted.

## Context

Issue 654. It changes [0178](0178-the-pantry-with-use-first-and-a-panel.md) and [0087](0087-shopping-and-pantry-in-one-line-rows.md) in part. A row's state stepped on each press, so Low to Have passed through Out, and moving an item meant opening its panel. Nothing put the same item in a second location with its state, amount and date.

## Decision

1. **A row is a name and a ⋮ menu** with Have, Low, Out, "Move to…" and "Copy to…". The last two need a second location. A chosen state is sent at once, with Undo.
2. **A tag only for low and out**, beside the name.
3. **A dialog asks where**, one button for each other location; one that already holds the item is disabled.
4. **A copy keeps everything**: the food or own words, state, exact amount and use-by date.
5. **Copying is one server command** (`CopyPantryStock`), so it is all or nothing: one version step and one notice.

## Costs accepted

1. The commonest change takes two taps.
2. A copied exact amount is counted in both locations until someone corrects it.

## Not chosen

1. **One menu line for each location.** The menu grows with the household's locations, twice over.
2. **Adding, then setting the amount and date, from the app.** A failure between the calls leaves half a copy.
