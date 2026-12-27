using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>One or more meals cannot be changed or removed, so nothing was. Each refusal is also a reason.</summary>
public sealed class PlannedMealChangesRefused : Error
{
    public PlannedMealChangesRefused(IReadOnlyList<PlannedMealChangeRefusal> refusals)
        : base("some meals cannot be changed")
    {
        Refusals = refusals;
        foreach (var refusal in refusals)
            Reasons.Add(refusal.Error);
    }

    public IReadOnlyList<PlannedMealChangeRefusal> Refusals { get; }
}
