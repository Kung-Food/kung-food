using KungFood.Domain.Households;

namespace KungFood.Application.PublicRecipes;

/// <summary>Turns the public page of a recipe off and deletes its link. A recipe that has none is left as it is.</summary>
public sealed record TurnOffPublicRecipeLink(Caller Caller, Guid RecipeId) : IHouseholdScoped;
