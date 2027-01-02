using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Repositories;

namespace KungFood.Interactors.Recipes;

/// <summary>What the household's recipe list adds to a listed recipe.</summary>
internal static class RecipeListingDetails
{
    /// <summary>The listings, each with its photo, cookbooks by id, when the caller last opened it, when it was last cooked and each eater's newest verdict.</summary>
    public static async Task<IReadOnlyList<RecipeListing>> AddDetailsAsync(
        Caller caller,
        IReadOnlyList<RecipeListing> listed,
        IReadOnlyDictionary<Guid, RecipePhoto> photos,
        IReadOnlyList<Eater> roster,
        ICookLogRepository cookLog,
        ICookbookRepository cookbooks,
        IRecipeViewRepository views,
        CancellationToken cancellationToken
    )
    {
        var householdId = caller.HouseholdId;
        var cookbookIds = (
            await cookbooks.ListMembershipsAsync(householdId, cancellationToken)
        ).ToLookup(m => m.RecipeId, m => m.CookbookId);
        var viewed = await views.ListTimesAsync(householdId, caller.AccountId, cancellationToken);
        var cooked = await RecipeListingCooking.AddCookingAsync(
            householdId,
            listed,
            roster,
            cookLog,
            cancellationToken
        );
        return
        [
            .. cooked.Select(r =>
                r with
                {
                    Photo = photos.GetValueOrDefault(r.Id),
                    CookbookIds = cookbookIds.Contains(r.Id)
                        ? [.. cookbookIds[r.Id].Order()]
                        : null,
                    LastViewedAt = viewed.TryGetValue(r.Id, out var at) ? at : null,
                }
            ),
        ];
    }
}
