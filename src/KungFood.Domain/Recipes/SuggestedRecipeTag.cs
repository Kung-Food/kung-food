namespace KungFood.Domain.Recipes;

/// <summary>A tag suggested for a recipe. New when the household has no tag with its key.</summary>
public sealed record SuggestedRecipeTag(string Label, bool IsNew);
