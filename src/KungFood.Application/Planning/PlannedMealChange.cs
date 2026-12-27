namespace KungFood.Application.Planning;

/// <summary>What to change of one planned meal. What is null stays as it is.</summary>
/// <param name="Scale">An exact fraction or decimal as typed ("3/2", "0.5").</param>
/// <param name="Note">A blank note removes the note.</param>
public sealed record PlannedMealChange(
    Guid MealId,
    DateOnly? Day = null,
    string? Scale = null,
    IReadOnlyList<Guid>? EaterIds = null,
    string? Note = null
);
