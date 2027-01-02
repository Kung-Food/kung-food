using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using KungFood.Application.Recipes;
using KungFood.Contracts;

namespace KungFood.Web.Mapping;

/// <summary>Turns recipe copies into their answers, each with its stamp.</summary>
internal static class RecipeCopyMapping
{
    private const int StampBytes = 16;

    /// <summary>The copy's answer, stamped with a hash of the JSON that <paramref name="json"/> writes of its recipe and listing.</summary>
    public static RecipeCopyDetail ToDetail(this RecipeCopy copy, JsonSerializerOptions json)
    {
        var recipe = copy.Recipe.ToDetail();
        var listing = copy.Listing.ToListItem();
        var hash = SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(new { recipe, listing }, json)
        );
        return new RecipeCopyDetail(
            recipe.Id,
            Base64Url.EncodeToString(hash.AsSpan(0, StampBytes)),
            recipe,
            listing
        );
    }
}
