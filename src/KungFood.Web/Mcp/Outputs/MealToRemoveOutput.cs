namespace KungFood.Web.Mcp.Outputs;

/// <param name="Day"><c>yyyy-MM-dd</c>.</param>
internal sealed record MealToRemoveOutput(Guid MealId, string Title, string Day);
