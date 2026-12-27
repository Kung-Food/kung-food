namespace KungFood.Repositories;

/// <summary>Each person's last view of each recipe of a household.</summary>
public interface IRecipeViewRepository
{
    /// <summary>Keeps the later of this time and the one stored, and returns it; null when the household lacks the recipe.</summary>
    Task<DateTimeOffset?> RecordAsync(
        Guid householdId,
        Guid accountId,
        Guid recipeId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>The person's view times in the household, by recipe id.</summary>
    Task<IReadOnlyDictionary<Guid, DateTimeOffset>> ListTimesAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    );
}
