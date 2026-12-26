using KungFood.Domain.Households;
using KungFood.Domain.Recipes;

namespace KungFood.Application.Recipes;

/// <summary>Lists the household's recipes, narrowed by search, tags and cookbook.</summary>
/// <param name="Search">Only the recipes that match; blank means no search.</param>
/// <param name="Tags">Only the recipes that have every one of these tags.</param>
/// <param name="CookbookId">Only the recipes in this cookbook.</param>
/// <param name="Order">The order of a search; without a search the list is by title whatever this says.</param>
public sealed record ListRecipes(
    Caller Caller,
    string? Search = null,
    IReadOnlyList<string>? Tags = null,
    Guid? CookbookId = null,
    RecipeSearchOrder Order = RecipeSearchOrder.BestMatch
) : IHouseholdScoped;
