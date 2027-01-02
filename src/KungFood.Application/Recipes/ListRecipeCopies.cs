using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>Reads many of the household's recipes at once, each as its page and the recipe list show it to the caller.</summary>
/// <param name="RecipeIds">The recipes wanted, in the order wanted; null means every recipe, last saved first.</param>
public sealed record ListRecipeCopies(Caller Caller, IReadOnlyList<Guid>? RecipeIds = null)
    : IHouseholdScoped;
