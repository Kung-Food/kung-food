namespace KungFood.Domain.Recipes;

/// <summary>What a model made of one recipe: tag labels, best first, in the shape it is asked for.</summary>
public sealed record RecipeTagSuggestionAnswer(IReadOnlyList<string> Tags);
