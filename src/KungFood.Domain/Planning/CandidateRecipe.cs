using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>A recipe the proposal may pick from, with its time in minutes when it has one and its tags as typed.</summary>
public sealed record CandidateRecipe(
    Guid Id,
    string Title,
    int? Minutes = null,
    IReadOnlyList<string>? Tags = null
)
{
    /// <summary>Creates a candidate from a listed recipe, with the time the recipe list shows.</summary>
    public static CandidateRecipe CreateFromListing(RecipeListing listing) =>
        new(listing.Id, listing.Title, listing.ShownMinutes, listing.Tags);
}
