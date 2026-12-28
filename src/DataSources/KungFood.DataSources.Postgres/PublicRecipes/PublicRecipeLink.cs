namespace KungFood.DataSources.Postgres.PublicRecipes;

public sealed class PublicRecipeLink
{
    public Guid HouseholdId { get; set; }

    public Guid RecipeId { get; set; }

    public string Token { get; set; } = "";

    public Guid CreatedBy { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
