using KungFood.Domain.Pantry;
using KungFood.Domain.Shopping;

namespace KungFood.Application.Planning;

/// <summary>
/// The list as it would be, the ids of its items the meals and then the held recipe change, what the meals need on their own, whether
/// the pantry holds anything, the foods it left out of what the meals need, the recipes of the meals, and those of them whose share on the
/// present list would be replaced.
/// </summary>
public sealed record WeekShoppingPreview(
    ShoppingListView List,
    IReadOnlyList<Guid> Changed,
    IReadOnlyList<Guid> ChangedByRecipe,
    IReadOnlyList<ThingsToBuyAisle> Things,
    bool Stocked,
    IReadOnlyList<LeftOutFood> LeftOut,
    IReadOnlyList<WeekRecipeToShop> Recipes,
    IReadOnlyList<Guid> ReplacedRecipeIds
);
