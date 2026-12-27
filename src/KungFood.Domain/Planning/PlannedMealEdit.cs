using KungFood.Kitchen;

namespace KungFood.Domain.Planning;

/// <summary>What to change of one planned meal. What is null stays as it is.</summary>
/// <param name="ChangesNote">Whether the note changes; a null <paramref name="Note"/> then removes it.</param>
public sealed record PlannedMealEdit(
    Guid MealId,
    DateOnly? Day = null,
    Rational? Scale = null,
    IReadOnlyList<Guid>? EaterIds = null,
    bool ChangesNote = false,
    string? Note = null
);
