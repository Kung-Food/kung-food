namespace KungFood.Domain.Planning;

/// <summary>The eaters an edit adds to a meal, as a meal for <see cref="PlanCheck"/> to check.</summary>
public sealed record AddedMealEaters(Guid MealId, PlanCheckMeal Meal);
