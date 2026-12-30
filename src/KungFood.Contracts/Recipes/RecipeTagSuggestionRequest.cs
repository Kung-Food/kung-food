namespace KungFood.Contracts;

/// <summary>A recipe as it stands, saved or not, to suggest tags for.</summary>
/// <param name="Title">The recipe's name; blank is refused.</param>
/// <param name="Ingredients">The text of each ingredient line, in order. Omitted means none.</param>
/// <param name="Steps">The text of each step, in order. Omitted means none.</param>
/// <param name="Tags">The tags the recipe has. Omitted means none.</param>
public sealed record RecipeTagSuggestionRequest(
    string? Title = null,
    IReadOnlyList<string>? Ingredients = null,
    IReadOnlyList<string>? Steps = null,
    IReadOnlyList<string>? Tags = null
);
