using KungFood.Domain.Households;

namespace KungFood.Application.PublicRecipes;

/// <summary>Turns the public page of a recipe on, or answers the link it already has.</summary>
public sealed record TurnOnPublicRecipeLink(Caller Caller, Guid RecipeId) : IHouseholdScoped;
