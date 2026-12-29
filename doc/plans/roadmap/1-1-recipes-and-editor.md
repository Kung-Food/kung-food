# Recipes and the editor

Phase 1, item 1. [Epic 8](https://github.com/Kung-Food/kung-food/issues/8). Recipe model, structured editor with groups, versions.

## Built

- A recipe is created, read, updated and listed through the API.
- The editor has groups, typed ingredient lines with chips for what the parser read, and steps.
- Reordering by mouse, touch and keyboard ([ADR 0018](../../decisions/0018-sortablejs-for-drag.md)).
- Pasting a block of ingredients.
- Steps link ingredient lines with `@` ([ADR 0019](../../decisions/0019-step-ingredient-links.md)).
- The ingredients a step names without a link are found when a recipe is shown, and open their line in a popover ([ADR 0196](../../decisions/0196-ingredients-named-in-a-step-are-found-when-shown.md), issue 599).
- The editor looks like the recipe page, opens one row at a time and undoes every change ([ADR 0180](../../decisions/0180-the-recipe-page-is-the-editor.md), issue 565).
- Every save is kept as a version with a readable history and a restore ([ADR 0017](../../decisions/0017-recipe-versions-as-snapshots.md)).
- A recipe's yield, times and notes, kept from an import, edited by hand and versioned ([ADR 0035](../../decisions/0035-yield-times-and-notes.md), issue 172).
- Editing, history and restore are online only.
