using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>Reads the shopping list as it would be with the named meals of a week, or those still to put on, and then a held recipe, on it. It changes nothing.</summary>
/// <param name="Monday">The week's Monday.</param>
/// <param name="LeaveOutPantry">Whether the lines the pantry covers stay off the list.</param>
/// <param name="RecipeId">A recipe held over the week, put on at 1 times; null for none.</param>
/// <param name="From">The first day whose meals count when none are named; null for the whole week.</param>
public sealed record PreviewWeekOnShoppingList(
    Caller Caller,
    DateOnly Monday,
    IReadOnlyList<Guid>? MealIds,
    bool LeaveOutPantry,
    Guid? RecipeId,
    DateOnly? From = null
) : IHouseholdScoped;
