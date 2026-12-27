namespace KungFood.Domain.Planning;

/// <summary>Why a planned meal cannot be edited or removed as asked.</summary>
public enum PlannedMealProblem
{
    NoSuchMeal,
    NamedTwice,
    AlsoRemoved,
    NothingToChange,
    NotRecipeMeal,
    DayOutsideWeek,
    DayFull,
    LeftoversBeforeSource,
    SourceAfterLeftovers,
}
