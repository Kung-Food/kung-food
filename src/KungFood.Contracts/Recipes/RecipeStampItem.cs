namespace KungFood.Contracts;

/// <summary>A recipe and the stamp of its copy.</summary>
/// <param name="Id">The recipe's id.</param>
/// <param name="Stamp">Opaque. The same as long as the recipe's copy is the same.</param>
public sealed record RecipeStampItem(Guid Id, string Stamp);
