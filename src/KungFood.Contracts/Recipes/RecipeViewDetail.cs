namespace KungFood.Contracts;

/// <summary>The signed-in person's last view of a recipe.</summary>
/// <param name="LastViewedAt">The time stored.</param>
public sealed record RecipeViewDetail(DateTimeOffset LastViewedAt);
