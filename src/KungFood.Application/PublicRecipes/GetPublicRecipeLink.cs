using KungFood.Domain.Households;

namespace KungFood.Application.PublicRecipes;

/// <summary>Asks for the public link of a recipe of the caller's household; the answer is null when it is off.</summary>
public sealed record GetPublicRecipeLink(Caller Caller, Guid RecipeId) : IHouseholdScoped;
