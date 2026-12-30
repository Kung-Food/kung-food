namespace KungFood.Contracts;

/// <summary>A tag suggested for a recipe.</summary>
/// <param name="Label">The tag, in the household's spelling when it has it.</param>
/// <param name="IsNew">True when no recipe of the household has the tag.</param>
public sealed record SuggestedRecipeTagItem(string Label, bool IsNew);
