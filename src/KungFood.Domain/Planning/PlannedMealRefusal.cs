namespace KungFood.Domain.Planning;

/// <summary>A meal of a batch that cannot be edited or removed as asked, and why.</summary>
public sealed record PlannedMealRefusal(Guid MealId, PlannedMealProblem Problem);
