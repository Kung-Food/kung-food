using System.Text;
using KungFood.Domain.Recipes;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class SearchReply
{
    /// <summary>Answers one page of the recipes found: at most <paramref name="limit"/> of them, after the first <paramref name="offset"/>.</summary>
    public static CallToolResult From(
        string? query,
        IReadOnlyList<RecipeListing> found,
        int offset,
        int limit
    )
    {
        var hits = found.Skip(offset).Take(limit).Select(ToHit).ToList();
        var end = offset + hits.Count;
        int? nextOffset = end < found.Count ? end : null;
        var text = new StringBuilder();
        text.AppendLine(DescribePage(query, found.Count, offset, hits.Count));
        foreach (var (hit, number) in hits.Select((h, i) => (h, offset + i + 1)))
        {
            text.Append($"{number}. {hit.Title} (id {hit.Id})");
            if (hit.Tags.Count > 0)
                text.Append($"; tags: {string.Join(", ", hit.Tags)}");
            if (hit.Minutes is not null)
                text.Append($"; {hit.Minutes} min");
            if (hit.MatchedIn is not null)
                text.Append($"; matched in {hit.MatchedIn}: {hit.MatchedText}");
            if (hit.LastCookedOn is not null)
                text.Append($"; last cooked {hit.LastCookedOn}");
            text.AppendLine();
        }
        if (nextOffset is not null)
            text.AppendLine($"There are more: ask again with offset {nextOffset}.");
        if (hits.Count > 0)
            text.AppendLine("Use get_recipe with an id to read one recipe in full.");

        return McpReply.Success(
            text.ToString().TrimEnd(),
            new RecipeSearchOutput(hits.Count, found.Count, nextOffset, hits)
        );
    }

    private static string DescribePage(string? query, int total, int offset, int count)
    {
        if (total == 0)
            return "No recipes found.";
        if (count == 0)
            return $"No more recipes: there are {total}.";
        var words = string.IsNullOrWhiteSpace(query) ? "" : $" for \"{query.Trim()}\"";
        return count == total
            ? $"{total} {(total == 1 ? "recipe" : "recipes")}{words}:"
            : $"Recipes {offset + 1} to {offset + count} of {total}{words}:";
    }

    private static RecipeHitOutput ToHit(RecipeListing listing) =>
        new(
            listing.Id,
            listing.Title,
            listing.Tags ?? [],
            listing.Match is { Kind: not RecipeMatchKind.Title } match
                ? match.Kind.ToString().ToLowerInvariant()
                : null,
            listing.Match is { Kind: not RecipeMatchKind.Title } found ? found.Text : null,
            listing.LastCookedOn?.ToString("yyyy-MM-dd"),
            listing.ShownMinutes
        );
}
