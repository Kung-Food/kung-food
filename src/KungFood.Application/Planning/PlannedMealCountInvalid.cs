using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>The call names no meal, or more meals than it may.</summary>
public sealed class PlannedMealCountInvalid(int max)
    : Error("the number of meals named is not valid")
{
    public int Max { get; } = max;
}
