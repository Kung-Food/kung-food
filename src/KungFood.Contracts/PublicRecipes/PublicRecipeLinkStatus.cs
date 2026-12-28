namespace KungFood.Contracts;

/// <summary>The public link of a recipe: where its page is, or nothing when the page is off.</summary>
/// <param name="Path">The page's path on this server, <c>/r/{token}</c>; null when the page is off. Whoever has it can read the recipe.</param>
/// <param name="CreatedAt">When the link was made; null when the page is off.</param>
public sealed record PublicRecipeLinkStatus(string? Path, DateTimeOffset? CreatedAt);
