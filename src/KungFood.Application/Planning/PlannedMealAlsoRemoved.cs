using FluentResults;

namespace KungFood.Application.Planning;

public sealed class PlannedMealAlsoRemoved() : Error("the meal is changed and removed in one call");
