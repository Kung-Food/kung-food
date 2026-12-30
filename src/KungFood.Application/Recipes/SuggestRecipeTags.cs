using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>
/// Asks a model to suggest tags for a recipe as the texts given describe it, saved or not. Nothing is saved.
/// The answer is empty, and no model is asked, when the recipe has as many tags as it may.
/// </summary>
public sealed record SuggestRecipeTags(
    Caller Caller,
    string Title,
    IReadOnlyList<string> Ingredients,
    IReadOnlyList<string> Steps,
    IReadOnlyList<string> Tags
) : IHouseholdScoped;
