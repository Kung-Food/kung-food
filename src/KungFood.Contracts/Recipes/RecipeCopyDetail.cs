namespace KungFood.Contracts;

/// <summary>Everything a client needs to keep one recipe.</summary>
/// <param name="Id">The recipe's id.</param>
/// <param name="Stamp">Opaque. The same as long as <c>recipe</c> and <c>listing</c> are.</param>
/// <param name="Recipe">What reading the recipe answers.</param>
/// <param name="Listing">The recipe's item in the recipe list, for the signed-in person.</param>
public sealed record RecipeCopyDetail(
    Guid Id,
    string Stamp,
    RecipeDetail Recipe,
    RecipeListItem Listing
);
