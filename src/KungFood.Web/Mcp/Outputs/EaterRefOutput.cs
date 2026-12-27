namespace KungFood.Web.Mcp.Outputs;

/// <param name="Id">The eater's id, which commit_week_plan and update_week_plan take in eaterIds.</param>
internal sealed record EaterRefOutput(Guid Id, string Name);
