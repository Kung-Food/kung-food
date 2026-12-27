namespace KungFood.DataSources.Postgres.RecipeViews;

/// <summary>When one person last opened one recipe of their household.</summary>
public sealed class RecipeView
{
    public Guid HouseholdId { get; set; }

    public Guid AccountId { get; set; }

    public Guid RecipeId { get; set; }

    public DateTimeOffset ViewedAt { get; set; }
}
