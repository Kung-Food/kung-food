# 0670: Suggested tags for one recipe, from the texts in the editor, picked one by one

Date: 2026-12-29. Area: recipes, models, web app. Status: accepted.

## Context

Issue 670. A cookbook's recipes can be tagged by suggestion ([0105](0105-suggested-tags.md)), from titles only; a member writing one recipe had no such help. It builds on tags ([0038](0038-recipe-tags.md)) and the gateway ([0023](0023-model-gateway.md)). AI proposes, people approve ([hard rule 3](../../CLAUDE.md#hard-rules)).

## Decision

1. **A query, `SuggestRecipeTags`**, on `POST .../recipes/tag-suggestions` with the title, ingredient lines, steps and tags **as the editor holds them**, so a new recipe, an import and unsaved changes work. It answers `{ tags: [{ label, isNew }] }` and writes nothing.
2. **What the model is given** as JSON: those texts and the household's 200 most used tags. No ids, notes or photos. The texts are bounded, since they come from a request: title 200 characters, 100 ingredient lines of 200, 50 steps of 500, each recipe tag 40. The capability `SuggestRecipeTags` is routed as `SuggestCookbookTags` is: the same small model and price.
3. **Code guards the answer** (`RecipeTagSuggestions` in the Domain): a label that breaks a tag's rules, repeats another or is on the recipe is dropped; a tag the household has takes its spelling; the household's tags come first, then new ones; at most 5, and never past the recipe's 20. An answer with nothing left is `model-answer-not-usable`, so what a model answers is 1 to 5 tags. A recipe with 20 tags gets an empty answer and no model is asked. A blank title is `recipe-invalid`.
4. **Diet and allergy tags** are refused in the instructions only, as in [0105](0105-suggested-tags.md) decision 6.
5. **On the page**, "Suggest tags" sits beside the tags field, when a model is available, there is a connection, a title and fewer than 20 tags. Each suggestion is a chip; tapping it adds the tag as typing it would, so Undo takes it back, and nothing is saved until the recipe is. A key held down or a double click adds one tag or asks once, so quick presses in one spot count as one, and the focus never goes to a field where Enter saves the recipe. There is no sheet and no "Add all": there are at most five.

## Tried on a real model

None. A trial needs the owner's yes.

## Costs accepted

1. The recipe's text is sent to the model.
2. A model may suggest a diet or allergy tag in spite of the instructions; the member sees it before adding it.
3. A long recipe is cut, so a tag that depends on a late step can be missed.

## Not built

An editor of a shared cookbook, diet and allergy tags, an "Add all" button, suggesting without being asked, asking again with a wish in words, the mobile app and an MCP tool.
