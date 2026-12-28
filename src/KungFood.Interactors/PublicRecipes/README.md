# Public recipes

One recipe has its own public link, `/r/<token>`, that anyone reads with no account. Decision: [ADR 0219](../../../doc/decisions/0219-a-public-link-for-one-recipe.md).

## Rules

1. The token is made by `PublicRecipeRules.GenerateToken` and stored as it is (`PublicRecipeLinks`), so the panel can show it again. Turning on answers the link the recipe has; turning off deletes it. An owner message on a recipe the household does not have is `NoSuchRecipe`, also when it is shared with it.
2. A public message (`ReadLinkedRecipe`, `ReadLinkedRecipePhotoImage`) carries no `Caller`: the token is the only credential. `PublicRecipeRules.IsToken` refuses a token not shaped like ours before any read, and `FindByTokenAsync` is the one lookup that ignores the household filter. Every later read uses the existing ports with the household it returned.
3. Every way of not being there is `NoSuchPublicPage`: no such token, a recipe deleted, a household suspended, a photo that is not ready or has no such variant.
4. The page is made by `PublicRecipePages`, shared with [Public cookbooks](../PublicCookbooks/README.md), with no cookbook name.
5. A read never changes anything.

## Where things are

`PublicRecipeLinksController` (the household that has the recipe) and `PublicRecipePagesController` with `PublicPages/` (the HTML). Web app: `features/recipe/share/RecipeSharePanel.vue`.
