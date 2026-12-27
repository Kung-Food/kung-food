namespace KungFood.Web.Mcp.Outputs;

/// <param name="Low">Whether the pantry is running low on it.</param>
internal sealed record LeftOutFoodOutput(string Name, bool Low);
