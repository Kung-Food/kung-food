using KungFood.Contracts;
using KungFood.Domain.PublicRecipes;

namespace KungFood.Web.Mapping;

internal static class PublicRecipeMapping
{
    /// <summary>Gives the link's path on this server, or nothing when the page is off.</summary>
    public static PublicRecipeLinkStatus ConvertToStatus(this PublicRecipeLink? link) =>
        new(link is null ? null : PublicRecipeRules.BuildRecipePath(link.Token), link?.CreatedAt);
}
