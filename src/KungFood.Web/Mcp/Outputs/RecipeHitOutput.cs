namespace KungFood.Web.Mcp.Outputs;

/// <param name="MatchedIn">Where the search matched when it was not the title: ingredient, step, note or tag.</param>
/// <param name="MatchedText">The matching part's text.</param>
/// <param name="LastCookedOn">The newest date the recipe was cooked on, <c>yyyy-MM-dd</c>.</param>
/// <param name="Minutes">The time the recipe list shows: the total, or prep plus cook when both are given.</param>
internal sealed record RecipeHitOutput(
    Guid Id,
    string Title,
    IReadOnlyList<string> Tags,
    string? MatchedIn,
    string? MatchedText,
    string? LastCookedOn,
    int? Minutes
);
