using System.ComponentModel;

namespace KungFood.Web.Mcp.Inputs;

internal sealed record PlannedMealChangeEntry(
    [property: Description("The planned meal's id, as get_week_plan gives it.")] string MealId,
    [property: Description(
        "The day to move it to, yyyy-MM-dd, a day of the same week. Leave out to keep its day."
    )]
        string? Day = null,
    [property: Description(
        "How much to cook, as an exact fraction or decimal such as 1/2, 3/2 or 0.5; recipe meals only. Leave out to keep it."
    )]
        string? Scale = null,
    [property: Description(
        "Everyone who is to eat it, as eater ids from get_week_plan; name every eater for the whole household. Leave out to keep who eats."
    )]
        IReadOnlyList<string>? EaterIds = null,
    [property: Description(
        "The new note, at most 200 characters; an empty string removes the note. Leave out to keep it."
    )]
        string? Note = null
);
