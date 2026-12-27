using KungFood.Domain.Pantry;
using KungFood.Domain.Planning;
using KungFood.Domain.Shopping;

namespace KungFood.Application.Planning;

/// <summary>What adding a week to the shopping list did: the recipes that went on, which of them replaced an earlier share, the list as kept, the week, and the foods on hand that were left out.</summary>
public sealed record WeekAddedToShoppingList(
    IReadOnlyList<WeekRecipeToShop> Recipes,
    IReadOnlyList<Guid> ReplacedRecipeIds,
    ShoppingListView List,
    WeekPlanView Week,
    IReadOnlyList<LeftOutFood> LeftOut
);
