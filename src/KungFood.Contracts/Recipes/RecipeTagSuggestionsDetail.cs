namespace KungFood.Contracts;

/// <summary>What a model suggests as tags for a recipe. Nothing is saved.</summary>
/// <param name="Tags">The household's tags first, then new ones, each best first; empty when the recipe can have no more tags.</param>
public sealed record RecipeTagSuggestionsDetail(IReadOnlyList<SuggestedRecipeTagItem> Tags);
