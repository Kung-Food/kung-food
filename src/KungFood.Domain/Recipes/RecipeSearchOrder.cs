namespace KungFood.Domain.Recipes;

/// <summary>The order of a search: it picks which matches are kept under the limit and how they are listed.</summary>
public enum RecipeSearchOrder
{
    /// <summary>Full-text rank, then similarity with the title above the lines, then newest.</summary>
    BestMatch,

    /// <summary>Title ignoring case and accents, then best match.</summary>
    Title,

    /// <summary>Title in reverse, then best match.</summary>
    TitleDescending,

    /// <summary>Created newest first, then best match.</summary>
    Newest,

    /// <summary>Last saved first, then best match.</summary>
    RecentlyEdited,
}
