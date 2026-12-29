# Cookbooks, tags and search

Phase 1, item 6. [Epic 15](https://github.com/Kung-Food/kung-food/issues/15).

## Built

- Search over title, ingredient lines, notes and steps, forgiving typos, accents and word forms, with where it matched ([ADR 0037](../../decisions/0037-recipe-search.md), issue 177).
- An offline search of the recipes kept on the device ([ADR 0037](../../decisions/0037-recipe-search.md)).
- Tags on a recipe: added in the editor, seen and followed on the recipe, filtered in the list and found by search ([ADR 0038](../../decisions/0038-recipe-tags.md), issue 179).
- A member renames a tag on the recipe list, or merges it into another by giving it that tag's name ([ADR 0072](../../decisions/0072-renaming-and-merging-tags.md), issue 299).
- Each recipe with a renamed tag becomes a new version, and renaming needs a connection ([ADR 0072](../../decisions/0072-renaming-and-merging-tags.md)).
- Cookbooks: named, ordered collections of recipes, made and filled from the cookbooks pages or the recipe page ([ADR 0041](../../decisions/0041-cookbooks.md), issue 186).
- Cookbooks are reordered by mouse, touch or keyboard, online only ([ADR 0041](../../decisions/0041-cookbooks.md)).
- The recipe list can be narrowed to one cookbook, together with the search and the tags, kept in the address as `?cookbook=` and needing a connection (addendum to [ADR 0041](../../decisions/0041-cookbooks.md), issue 295).

## Not built

- Uploading a cookbook cover.
- Other structured filters.
- Semantic search.
- Cookbooks in export.
- Deleting a tag everywhere.
- "Any of" tag filtering.
- Searching cook-log notes.
