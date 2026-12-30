# Cookbooks, tags and search

Phase 1, item 6. [Epic 15](https://github.com/Kung-Food/kung-food/issues/15).

## Built

- Search over title, ingredient lines, notes and steps, forgiving typos, accents and word forms, with where it matched ([ADR 0037](../../decisions/0037-recipe-search.md), issue 177).
- An offline search of the recipes kept on the device ([ADR 0037](../../decisions/0037-recipe-search.md)).
- Tags on a recipe: added in the editor, seen and followed on the recipe, filtered in the list and found by search ([ADR 0038](../../decisions/0038-recipe-tags.md), issue 179).
- A member renames a tag on the recipe list, or merges it into another by giving it that tag's name ([ADR 0072](../../decisions/0072-renaming-and-merging-tags.md), issue 299).
- Each recipe with a renamed or merged tag becomes a new version, and both need a connection ([ADR 0072](../../decisions/0072-renaming-and-merging-tags.md)).
- "Suggest tags" in the recipe editor, shown with a model, budget left, a connection, a title and under 20 tags ([ADR 0670](../../decisions/0670-suggested-tags-for-a-recipe.md), issue 670).
- For those suggestions a model is given the texts as they stand in the editor and the household's 200 most used tags; code guards 1 to 5 tags, the household's own first, each added when tapped ([ADR 0670](../../decisions/0670-suggested-tags-for-a-recipe.md)). Tried once on a real model.
- Cookbooks: named, ordered collections of recipes, made and filled from the cookbooks pages or the recipe page ([ADR 0041](../../decisions/0041-cookbooks.md), issue 186).
- Cookbooks are reordered by mouse, touch or keyboard, and are online only ([ADR 0041](../../decisions/0041-cookbooks.md)).
- The recipe list can be narrowed to one cookbook, together with the search and the tags, kept in the address as `?cookbook=` and needing a connection (addendum to [ADR 0041](../../decisions/0041-cookbooks.md), issue 295).

## Not built

- Uploading a cookbook cover.
- Other structured filters.
- Semantic search.
- Deleting a tag everywhere.
- "Any of" tag filtering.
- Searching cook-log notes.
