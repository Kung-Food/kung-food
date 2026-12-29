# MCP server

Phase 2, item 4. [Epic 21](https://github.com/Kung-Food/kung-food/issues/21). MCP server with OAuth and the first tool set; connect Claude and ChatGPT.

## Built

### Signing in

- `/mcp` on the main host, stateless Streamable HTTP, never reached with the session cookie ([ADR 0061](../../decisions/0061-mcp-server-with-access-tokens.md), issue 227).
- An access token a member makes on `/account` under "Connect Claude": shown once, only its hash kept, revoked at once, ten per member ([ADR 0061](../../decisions/0061-mcp-server-with-access-tokens.md)).
- A token's permissions are a set, chosen as checkboxes on `/account` when it is made ([ADR 0063](../../decisions/0063-mcp-week-plan-tools.md)).
- A token with no permission only reads, as does every token made before permissions existed ([ADR 0062](../../decisions/0062-mcp-shopping-list-changes.md)).
- `ChangePlannedMeals` and `ChangePantry` are checkboxes on the consent screen too ([ADR 0212](../../decisions/0212-mcp-changes-planned-meals.md), [ADR 0215](../../decisions/0215-mcp-reads-and-changes-the-pantry.md)).
- A token expires as chosen when it is made: 30 days, 90 days, a year or never; 90 days by default, and no earlier token expires ([ADR 0073](../../decisions/0073-access-token-expiry.md), issue 302).
- An expired token is refused at `/mcp` as a revoked one is; `/account` shows when each expires and marks one that has, which can still be removed ([ADR 0073](../../decisions/0073-access-token-expiry.md)).
- The app is an OAuth authorization server (OpenIddict) at `/oauth/authorize`, `/oauth/token` and `/oauth/revoke`, with metadata at `/.well-known/oauth-authorization-server` ([ADR 0080](../../decisions/0080-oauth-authorization-server.md), issue 328).
- OAuth clients are public ones known by a Client ID Metadata Document from `claude.ai` or `chatgpt.com`, more by `ClientMetadata:ExtraHosts` ([ADR 0080](../../decisions/0080-oauth-authorization-server.md)).
- The code flow with PKCE S256, rolling refresh tokens, and reference tokens for the one resource `/mcp` ([ADR 0080](../../decisions/0080-oauth-authorization-server.md)).
- A consent page at `/consent` where the member picks the household and the permissions ([ADR 0080](../../decisions/0080-oauth-authorization-server.md)).
- `/mcp` accepts OAuth tokens beside the hand-made ones, as the same caller and tool permissions ([ADR 0080](../../decisions/0080-oauth-authorization-server.md) slice B, issue 334).
- `/mcp` refuses a token of an ended connection, of a member who left the household or for another audience ([ADR 0080](../../decisions/0080-oauth-authorization-server.md)).
- A 401 at `/mcp` carries `WWW-Authenticate: Bearer resource_metadata=...` ([ADR 0080](../../decisions/0080-oauth-authorization-server.md)).
- The protected resource metadata is served at `/.well-known/oauth-protected-resource/mcp` and at the root ([ADR 0080](../../decisions/0080-oauth-authorization-server.md)).
- `/account` lists the member's connections (the client's host, household, what it may do, when allowed) and ends one ([ADR 0080](../../decisions/0080-oauth-authorization-server.md)).
- Allowing the same client in the same household again ends the earlier consent ([ADR 0080](../../decisions/0080-oauth-authorization-server.md)).

### Tools every token has

- `search_recipes`, `get_recipe` at an exact scale, servings and units, `get_week_plan` and `get_shopping_list` ([ADR 0061](../../decisions/0061-mcp-server-with-access-tokens.md)).
- `search_recipes` takes an optional `cookbookId`; `list_cookbooks` lists the cookbooks, and `get_cookbook` gives one's recipes in its order ([ADR 0071](../../decisions/0071-mcp-cookbook-tools.md), issue 300).
- `search_recipes` takes an `offset` and answers the total found, where the next page starts and each recipe's time ([ADR 0209](../../decisions/0209-mcp-search-answers-in-pages-with-times.md), issue 631).
- `get_recipe` says whether the recipe has a photo and its state ([ADR 0217](../../decisions/0217-mcp-sets-a-recipes-photo.md), issue 644).
- `get_week_plan` says which meals were put on the shopping list ([ADR 0211](../../decisions/0211-mcp-puts-a-week-on-the-shopping-list.md), issue 633).
- `propose_week_plan`: the app's own proposal for the empty days from today on, saving nothing ([ADR 0063](../../decisions/0063-mcp-week-plan-tools.md), issue 231).
- `validate_week_plan` checks meals as `commit_week_plan` takes them, with an optional time limit per day, against the night rules, and answers each fault as blocking or a warning, saving nothing ([ADR 0076](../../decisions/0076-the-week-solver.md), issue 310).
- `get_planning_context` reads one week for planning; it saves nothing and asks no model ([ADR 0127](../../decisions/0127-mcp-planning-context.md), issue 437).
- `get_planning_context` gives the open days from today on, the eaters with their ids, diets and the foods they do not eat, and the household's tags (up to 50) ([ADR 0127](../../decisions/0127-mcp-planning-context.md)).
- `get_planning_context` gives the recipes cooked most recently (up to 40) with each eater's newest verdict and who refused one twice, and the foods on hand with their use-by dates (up to 100) ([ADR 0127](../../decisions/0127-mcp-planning-context.md)).
- `preview_week_shopping` shows what `add_week_to_shopping_list` would do and changes nothing ([ADR 0211](../../decisions/0211-mcp-puts-a-week-on-the-shopping-list.md)).
- `get_pantry` ([ADR 0215](../../decisions/0215-mcp-reads-and-changes-the-pantry.md), issue 639).

### Tools behind a permission

- `ChangeShoppingList`: `update_shopping_list`, up to 50 entries of add, check, uncheck and remove in order, one notice ([ADR 0062](../../decisions/0062-mcp-shopping-list-changes.md), issue 229).
- Removing with `update_shopping_list` needs `confirm: true`, or the whole call changes nothing ([ADR 0062](../../decisions/0062-mcp-shopping-list-changes.md)).
- `ChangeShoppingList`: `add_week_to_shopping_list` puts the recipes of a week's meals on the list in one change as the app does ([ADR 0211](../../decisions/0211-mcp-puts-a-week-on-the-shopping-list.md), issue 633).
- `add_week_to_shopping_list` takes the meals from today on that are still to put on, or the ones named, and answers the recipes, the foods the pantry kept off and the list ([ADR 0211](../../decisions/0211-mcp-puts-a-week-on-the-shopping-list.md)).
- `ChangeWeekPlan`: `commit_week_plan`, 1 to 21 meals added in one change, all or nothing with each refused entry named, a scale, eaters and a note each ([ADR 0063](../../decisions/0063-mcp-week-plan-tools.md), issue 231).
- `commit_week_plan` never moves or removes a meal ([ADR 0063](../../decisions/0063-mcp-week-plan-tools.md)).
- `ChangePlannedMeals` (scope `plan:edit`, on no earlier token): `update_week_plan`, one all-or-nothing call that moves and removes meals of a week and changes their scale, eaters and note ([ADR 0212](../../decisions/0212-mcp-changes-planned-meals.md), issue 635).
- `update_week_plan` refuses an added eater with an allergy, removes only with `confirm: true` and leaves the shopping list as it is ([ADR 0212](../../decisions/0212-mcp-changes-planned-meals.md)).
- `ChangeRecipes`: `save_recipe` makes a recipe from ingredient lines as a cook writes them, read by the server with the pasted-text import's parser ([ADR 0064](../../decisions/0064-mcp-save-recipe.md), issue 233).
- `save_recipe` names the lines it could not read and any look-alike recipe, and saves anyway ([ADR 0064](../../decisions/0064-mcp-save-recipe.md)).
- `save_recipe` records the token's name and an optional `sourceUrl` as where the recipe came from, shown on the recipe page ([ADR 0064](../../decisions/0064-mcp-save-recipe.md)).
- `save_recipe` replaces a whole recipe given the version `get_recipe` returned, kept as a version; it never deletes or touches the photo ([ADR 0064](../../decisions/0064-mcp-save-recipe.md)).
- `ChangeRecipes`: `import_recipe` sends a web address or recipe text to the app's import ([ADR 0126](../../decisions/0126-mcp-import-recipe.md), issue 435).
- `import_recipe` answers with the import, its review address and, once drafted, the draft, waiting at most 20 seconds ([ADR 0126](../../decisions/0126-mcp-import-recipe.md)).
- The member reviews and saves that draft in the app; `import_recipe` saves nothing as a recipe ([ADR 0126](../../decisions/0126-mcp-import-recipe.md)).
- `ChangeRecipes`: `set_recipe_tags` makes the tags sent the recipe's tags and changes nothing else in it ([ADR 0195](../../decisions/0195-mcp-set-recipe-tags.md)).
- `ChangeRecipes`: `set_recipe_photo` copies a picture, or the photo a recipe page names, into a recipe as its photo, replacing one only with `confirm: true` ([ADR 0217](../../decisions/0217-mcp-sets-a-recipes-photo.md), issue 644).
- `ChangeCookLog` (on no earlier token): `log_cook`, one recipe cooked, sent as the app's own cook log command, never changing or deleting an entry ([ADR 0070](../../decisions/0070-mcp-log-cook.md), issue 292).
- `log_cook` takes a date (the cook log's rules; today by the server's UTC date when left out), an exact scale, a note and a verdict per eater (ids from `get_week_plan`'s `eaterRefs`) ([ADR 0070](../../decisions/0070-mcp-log-cook.md)).
- `ChangePantry` (scope `pantry:write`, on no earlier token): `update_pantry`, up to 100 entries of add, set, remove and add location in one change ([ADR 0215](../../decisions/0215-mcp-reads-and-changes-the-pantry.md), issue 639).
- Each `update_pantry` entry is all or nothing, and it removes only with `confirm: true` ([ADR 0215](../../decisions/0215-mcp-reads-and-changes-the-pantry.md)).

## Not built

- `insufficient_scope` step-up.
- `private_key_jwt`.
- Changing a connection's permissions.
- When a connection was last used.
- Verifying ChatGPT's connector.
- The other tools that change data.
- `what_can_i_make`.
- The cookbook tools that change data.
- Changing a token's expiry or permissions.
- A warning before a token expires.

## Not checked

- No real client (Claude, Claude Code, ChatGPT) has been connected yet, only the tests' stand-in.
