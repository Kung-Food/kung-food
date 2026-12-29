# 0217: MCP set_recipe_photo

Date: 2026-12-27. Area: MCP, photos. Status: accepted.

## Context

A member planning with an assistant had to open the web app to give a recipe a photo. `save_recipe` ([ADR 0064](0064-mcp-save-recipe.md)) never touches the photo, and the protocol gives a tool no file the person attached. The app already copies a page's photo when it imports, through the guarded fetcher ([ADR 0020](0020-guarded-page-fetch.md)).

## Decision

1. **`set_recipe_photo`** takes `id`, one of `photoUrl` or `pageUrl`, and `confirm`. It is for a token or connection with `ChangeRecipes`, required by `McpAccessPolicy.ChangeRecipes`. No new permission and no migration. Hints: not read-only, destructive, not idempotent, open world.
2. **The picture is copied, never hot-linked.** It comes through the guarded fetcher with its limits. A page is read by the import's page reader, and its image address is resolved against the page's final address (`ImportImageRules.ResolveAddress`). The picture is judged by its bytes, as an import's is: a format recipe photos take, at least 200 px on its longest edge. It is also decoded once before it is kept, so a damaged picture never takes the place of a good photo.
3. **A photo is replaced only with `confirm`**, because the old one is removed for good ([ADR 0033](0033-recipe-photos.md)). It is checked before anything is fetched, and again as the new one is kept, with the recipe's row locked: of several calls at once without `confirm`, one sets the photo and the others replace nothing.
4. **It is added as the app adds one.** `CopyRecipePhoto` is handled in `RecipePhotosHandlers` and ends in the same step as an upload, so the original is kept, the copies are made in the background and no version is made. A household at its storage quota is refused before anything is fetched.
5. **The answer** gives the recipe, whether a photo was replaced and where the picture came from, and asks the person to look at it in the app.
6. **`get_recipe` says `photo`**: `ready`, `preparing` or `failed`, null when there is none.

"AI proposes, people approve" is met as in [0064](0064-mcp-save-recipe.md): by the permission the member gave the token and the confirmation their client asks.

## Costs accepted

1. A photo kept from the web carries no note of its source, and shows on a public cookbook page like any other.
2. The assistant cannot see the picture, so it may set a wrong one.
3. A call may take up to about 40 s, for two fetches.
4. A photo attached to the conversation cannot be sent. The person adds it in the app.

## Not chosen

1. **The picture as base64 or a `data:` address.** A model would have to write the whole file out.
2. **A photo input on `save_recipe`.** A save would then fetch, and fail for a reason that is not the recipe's.
3. **Removing a photo.** The app does it, and nothing asked for it here.
