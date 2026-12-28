namespace KungFood.Domain.PublicRecipes;

/// <summary>Which household's recipe a public link opens.</summary>
public sealed record PublicRecipeAccess(Guid HouseholdId, Guid RecipeId);
