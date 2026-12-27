namespace KungFood.Web.Mcp.Outputs;

/// <param name="Result"><c>changed</c>, <c>removed</c> or <c>unchanged</c>.</param>
/// <param name="ShoppingListOutOfStep">True when the meal was put on the shopping list, which no longer matches it.</param>
internal sealed record UpdatedMealOutput(
    Guid MealId,
    string Title,
    string Result,
    string Message,
    bool ShoppingListOutOfStep
);
