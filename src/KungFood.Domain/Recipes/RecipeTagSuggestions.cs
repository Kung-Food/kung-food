namespace KungFood.Domain.Recipes;

/// <summary>The guards on what a model suggested as tags for one recipe.</summary>
public static class RecipeTagSuggestions
{
    public const int MaxSuggested = 5;
    public const int MaxHouseholdTags = 200;

    /// <summary>
    /// The answer cleaned, without a label that breaks a tag's rules, repeats another or is on the recipe already; the household's tags first,
    /// in its spelling, then new ones, both in answer order. At most <see cref="MaxSuggested"/>, and never past the recipe's <see cref="RecipeTags.Max"/>.
    /// </summary>
    /// <param name="household">All the household's tags.</param>
    /// <param name="current">The recipe's tags.</param>
    public static IReadOnlyList<SuggestedRecipeTag> GuardAnswer(
        IReadOnlyList<RecipeTagCount> household,
        IReadOnlyList<string> current,
        RecipeTagSuggestionAnswer answer
    )
    {
        var room = Math.Min(MaxSuggested, RecipeTags.Max - current.Count);
        var held = new Dictionary<string, string>();
        foreach (var tag in household)
            held.TryAdd(TagKey.BuildTagKey(tag.Label), tag.Label);
        var seen = current.Select(TagKey.BuildTagKey).ToHashSet();

        return
        [
            .. answer
                .Tags.Where(label => RecipeTags.FindNameFault(label) is null)
                .Select(label => RecipeTags.Clean(label)!)
                .Where(label => seen.Add(TagKey.BuildTagKey(label)))
                .Select(label =>
                    held.TryGetValue(TagKey.BuildTagKey(label), out var own)
                        ? new SuggestedRecipeTag(own, false)
                        : new SuggestedRecipeTag(label, true)
                )
                .OrderBy(tag => tag.IsNew)
                .Take(Math.Max(room, 0)),
        ];
    }
}
