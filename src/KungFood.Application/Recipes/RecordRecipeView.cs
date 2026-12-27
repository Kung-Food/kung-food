using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>Records that the caller opened a recipe of their household now.</summary>
public sealed record RecordRecipeView(Caller Caller, Guid RecipeId) : IHouseholdScoped;
