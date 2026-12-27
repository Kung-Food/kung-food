namespace KungFood.Contracts;

/// <summary>What the household has spent on calls on the server's model key this calendar month (UTC), against its monthly cap.</summary>
/// <param name="ModelConfigured">False when neither the server has a model provider set up nor the household has a key of its own; then nothing is spent and the figures only repeat the cap.</param>
/// <param name="BudgetSpent">True at or over the cap, so no model is asked until `ResetsAt`; a cap of zero is always spent. False for a household with a model key of its own.</param>
/// <param name="ServerPaused">True when the server has a model ceiling and every household together has reached it this month, so no model is asked until `ResetsAt`. False for a household with a model key of its own.</param>
/// <param name="SpentUsd">What this month's calls on the server's key cost, in US dollars, exactly as recorded.</param>
/// <param name="CapUsd">The most the household may spend in a month, in US dollars.</param>
/// <param name="Calls">How many calls on the server's key are counted.</param>
/// <param name="ResetsAt">The first instant of next month, when spending starts again from nothing.</param>
/// <param name="UsesHouseholdKey">True when the household has a model key of its own: its calls run on that key, neither the cap nor the server's ceiling holds them, and the figures here leave them out.</param>
/// <param name="HouseholdKeyNeedsSaving">True when the household's own model key can no longer be opened, so no model is asked until an owner saves it again. `UsesHouseholdKey` stays true.</param>
public sealed record ModelUsageDetail(
    bool ModelConfigured,
    bool BudgetSpent,
    bool ServerPaused,
    decimal SpentUsd,
    decimal CapUsd,
    int Calls,
    DateTimeOffset ResetsAt,
    bool UsesHouseholdKey,
    bool HouseholdKeyNeedsSaving
);
