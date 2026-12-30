# Cookbook organisation

Phase 3, item 6. [Epic 28](https://github.com/Kung-Food/kung-food/issues/28). AI cookbook organisation proposals.

## Built

- Sections: a cookbook can be divided into sections made by hand, each a name (unique in the cookbook, at most 50 sections) and its recipes in order, online only ([ADR 0101](../../decisions/0101-sections-in-a-cookbook.md), issue 378).
- The recipes in no section come first, then each section, which is still the cookbook's one order ([ADR 0101](../../decisions/0101-sections-in-a-cookbook.md)).
- The household that has the cookbook makes, renames and removes sections ("New section" under the recipes) ([ADR 0101](../../decisions/0101-sections-in-a-cookbook.md)).
- A recipe's panel and "Change order" move recipes between sections and move the sections, by mouse, touch and keyboard ([ADR 0101](../../decisions/0101-sections-in-a-cookbook.md)).
- A household that may edit a shared cookbook moves recipes and sections too, but does not make, rename or remove sections ([ADR 0101](../../decisions/0101-sections-in-a-cookbook.md)).
- A household that reads a cookbook, the public page, `get_cookbook` and the archive carry the sections ([ADR 0101](../../decisions/0101-sections-in-a-cookbook.md)).
- An empty section is shown only to the household that has it and to an editor changing the order ([ADR 0101](../../decisions/0101-sections-in-a-cookbook.md)).
- "Suggest sections", shown when a model is configured, the budget is not spent and 2 or more recipes are in no section ([ADR 0102](../../decisions/0102-suggested-sections.md), issue 380).
- "Suggest sections": a model sorts only the recipes in no section, into sections the cookbook has or new ones: at most 12 new, never over 50 in all, each new one with at least 2 recipes; code guards the answer ([ADR 0102](../../decisions/0102-suggested-sections.md)).
- "Suggest sections": the member ticks sections and recipes, renames a new section, and accepts, which is one all-or-nothing change; recipes the model left out stay in no section ([ADR 0102](../../decisions/0102-suggested-sections.md)).
- "Suggest sections" saves nothing until the member accepts, and a cookbook changed meanwhile is refused as `cookbook-sections-mismatch` ([ADR 0102](../../decisions/0102-suggested-sections.md)).
- "Suggest sections" was tried with a real model on ten invented cookbooks only; the ADR has what it did ([ADR 0102](../../decisions/0102-suggested-sections.md)).
- "Find duplicates" in the cookbook menu, shown with 2 or more recipes, with or without a model ([ADR 0103](../../decisions/0103-likely-duplicates-in-a-cookbook.md), issue 383).
- "Find duplicates": code (the import's comparison, with a title overlap of 0.5) groups recipes that were saved from one page, have matching names, or have similar names and ingredients ([ADR 0103](../../decisions/0103-likely-duplicates-in-a-cookbook.md)).
- "Find duplicates": the member sees why and takes the extra ones out of the cookbook; they stay in the household's recipes ([ADR 0103](../../decisions/0103-likely-duplicates-in-a-cookbook.md)).
- "Find duplicates": or the member marks the group as different, which the household is not asked again ([ADR 0182](../../decisions/0182-a-shelf-of-covers-and-panels-for-a-cookbook.md)).
- "Suggest tags" in the cookbook menu, shown when a model is configured, the budget is not spent and the cookbook has a recipe ([ADR 0105](../../decisions/0105-suggested-tags.md), issue 387).
- "Suggest tags": a model suggests tags for the cookbook's recipes, given titles, their tags and the household's 50 most used tags ([ADR 0105](../../decisions/0105-suggested-tags.md)).
- "Suggest tags": code guards the answer: a tag the household has is used in its spelling, a new one needs 2 recipes, at most 12 new, never a recipe over 20 tags ([ADR 0105](../../decisions/0105-suggested-tags.md)).
- "Suggest tags": no diet or allergy tag is asked for, but none is checked for ([ADR 0105](../../decisions/0105-suggested-tags.md)).
- "Suggest tags": the member ticks tags and recipes, renames a new tag, and accepts, which saves each recipe that gains a tag as its next version, one at a time, as renaming a tag does ([ADR 0105](../../decisions/0105-suggested-tags.md)).
- "Suggest tags": tags are only added, nothing is saved until the member accepts, and a cookbook changed meanwhile is refused as `cookbook-tags-mismatch` ([ADR 0105](../../decisions/0105-suggested-tags.md)).

## Not built

- Sections: moving recipes that are in a section by suggestion.
- Sections: adding a recipe straight into a section.
- Sections: a description or picture for a section.
- Sections: sections inside sections, and folding a section.
- Sections: filtering the recipe list by section, and sections in the side bar.
- Sections: the recipe page saying which section a recipe is in.
- Sections: MCP tools that change sections.
- Sections: an activity entry for a section.
- Duplicates: merging two recipes, or deleting a recipe from the sheet.
- Duplicates: comparing across cookbooks, or comparing photos.
- Duplicates: an editor of a shared cookbook finding them.
- Tags: removing or renaming tags by suggestion.
- Tags: a cookbook's suggestion from ingredients, or any suggestion from notes or photos (one recipe's, from its ingredients and steps, is in [item 1.6](1-6-cookbooks-tags-search.md)).
- Tags: diet and allergy tags.
- Tags: for many recipes at once outside a cookbook.
- Suggesting recipes for another cookbook.
- Moving a recipe between suggested sections or suggested tags before accepting.
- Asking again with a wish in words.
- Suggesting without being asked.
- Suggestions for an editor of a shared cookbook.
- An MCP tool.
- Undo in one step.
- Embeddings.
- Offline.

## Not checked

- "Suggest tags": no real model was tried ([ADR 0105](../../decisions/0105-suggested-tags.md)).
- "Find duplicates": the thresholds are judgement, not measured ([ADR 0103](../../decisions/0103-likely-duplicates-in-a-cookbook.md)).
