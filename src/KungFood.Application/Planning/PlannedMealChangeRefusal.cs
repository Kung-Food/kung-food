using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>Why the meal could not be changed or removed.</summary>
public sealed record PlannedMealChangeRefusal(Guid MealId, IError Error);
