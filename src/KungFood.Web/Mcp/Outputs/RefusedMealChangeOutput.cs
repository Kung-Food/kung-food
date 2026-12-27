namespace KungFood.Web.Mcp.Outputs;

/// <param name="MealId">The meal id as sent; null when the entry gave none.</param>
internal sealed record RefusedMealChangeOutput(string? MealId, string Reason);
