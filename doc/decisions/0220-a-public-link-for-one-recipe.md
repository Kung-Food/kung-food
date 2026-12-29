# 0220: A public link for one recipe: its own token, address and table, and the recipe page of a public cookbook

Date: 2026-12-28. Area: recipes, sharing, web app. Status: accepted.

## Context

Issue 650, on top of [ADR 0097](0097-a-public-page-for-a-cookbook.md) and [ADR 0189](0189-the-public-page-in-the-apps-look.md), where a public link for one recipe is listed as not built. The only way to hand one recipe to someone with no account is a cookbook that holds just that recipe.

## Decision

1. **One link per recipe**, off until a member of the household that has the recipe turns it on; any member may turn it on or off. `PublicRecipeLinks` holds the household, the recipe (the key), the token, who made it and when, and cascades from the recipe. The rules are the cookbook link's (0097, decisions 1, 3 and 4): the token itself is stored, turning on a link that is on answers it, turning off deletes it, turning on again makes a new one, it does not expire and it is not in the household export.
2. **The address is `/r/<token>`** and holds no recipe id. The owner's endpoints are `GET`, `PUT` and `DELETE /api/households/{householdId}/recipes/{recipeId}/public-link`. A recipe the household does not have, also one it reads or edits through a shared cookbook, is `no-such-recipe`.
3. **The page is the recipe page of a public cookbook** with no link back and no cookbook named. One internal service (`PublicRecipePages`) makes both, so what is left out, the photo rule and the JSON-LD cannot differ. The headers, the 404 page and the fonts are those of 0097 and 0189. With no yield, time or ingredients the preview description is "A recipe".
4. **The two links are independent.** Turning off a recipe's link leaves the cookbooks that hold it, and the other way round.
5. **In the app** the recipe page has Share, which opens a side panel with the same Public page section as a cookbook's. It needs a connection.

## Costs accepted

1. Those of 0097: the token in logs and history, a link that can be passed on, copies that turning off does not recall, any member may turn it on, a household that may edit the recipe through a shared cookbook changes what the public sees, no rate limit.
2. A second table, port and set of messages that are close to the cookbook's.
3. Nothing but the panel says a recipe is public: there is no mark and no list.

## Not built

An expiry date, choosing what is shown, how often it was read, saving a copy from the page, scaling or units, a mark on the recipe that it is public, a list of what is public, an MCP tool and the mobile app.

## Not chosen

1. **A cookbook with one recipe**, made or suggested for the member. It fills the shelf with cookbooks that are not cookbooks, the page names one, and turning it off means finding it.
2. **`/c/<token>` for both.** One address for two kinds of thing means every read looks in two places, and `/c/<token>/<recipeId>` would mean nothing for a recipe's token.
3. **The recipe id in the address.** The token already names the recipe, and the id is nothing the reader needs.
4. **One table for both links.** Its key would name neither, and the database could not cascade from the cookbook and the recipe.
