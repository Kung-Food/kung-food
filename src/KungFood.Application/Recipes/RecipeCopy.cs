using KungFood.Domain.Recipes;

namespace KungFood.Application.Recipes;

/// <summary>One recipe as its page shows it, with its item in the recipe list.</summary>
public sealed record RecipeCopy(Recipe Recipe, RecipeListing Listing);
