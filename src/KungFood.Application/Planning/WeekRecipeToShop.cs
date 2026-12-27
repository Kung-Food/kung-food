using KungFood.Kitchen;

namespace KungFood.Application.Planning;

/// <summary>A recipe that a week puts on the shopping list.</summary>
/// <param name="Title">Its current title.</param>
/// <param name="Scale">The exact sum of the scales of its meals that count.</param>
/// <param name="Days">The distinct days of those meals, in order.</param>
/// <param name="MealIds">Those meals.</param>
public sealed record WeekRecipeToShop(
    Guid RecipeId,
    string Title,
    Rational Scale,
    IReadOnlyList<DateOnly> Days,
    IReadOnlyList<Guid> MealIds
);
