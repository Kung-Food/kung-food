namespace KungFood.Domain.Models;

/// <summary>What a household's calls on the server's key in a month came to.</summary>
public sealed record ModelSpend(decimal CostUsd, int Calls)
{
    public static readonly ModelSpend None = new(0m, 0);
}
