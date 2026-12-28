using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Application.Storage;
using KungFood.Domain.Imports;

namespace KungFood.Web.Mcp;

/// <summary>Says why a photo was not set and what to do instead.</summary>
internal static class RecipePhotoRefusals
{
    public static string DescribeRefusal(IError error) =>
        "Nothing was changed: "
        + error switch
        {
            NoSuchRecipe =>
                "there is no recipe with that id in this household. Use search_recipes to find one.",
            RecipePhotoAddressInvalid =>
                $"the address must be a full http or https address with no user name, at most {ImportRules.UrlMaxLength} characters, such as https://example.com/soup.jpg.",
            RecipeHasPhoto =>
                "the recipe already has a photo, and a replaced photo cannot be brought back. Ask the person, then call again with confirm true.",
            StorageQuotaReached =>
                "the household is at its storage limit. Tell the person; no photo can be added until there is room.",
            RecipePhotoPageNotRead page => DescribePageFailure(page.Reason),
            RecipePhotoNotCopied picture => DescribePictureFailure(picture.Reason),
            _ => $"{error.Message}. Try again, or tell the person.",
        };

    private static string DescribePageFailure(ImportFailure failure) =>
        failure switch
        {
            ImportFailure.NothingReadable =>
                "that page names no recipe photo. Send the picture's own address as photoUrl.",
            ImportFailure.BlockedAddress =>
                "that page's address is private, leads somewhere private, or uses a port that is not the standard one, so it was not fetched. Send a public page.",
            ImportFailure.TooLarge =>
                "that page is larger than the size limit. Send the picture's own address as photoUrl.",
            ImportFailure.NotAWebPage =>
                "that address did not give a web page. If it is the picture itself, send it as photoUrl.",
            ImportFailure.TimedOut =>
                "that page took too long to answer. Try again, or send the picture's own address as photoUrl.",
            ImportFailure.Unreachable =>
                "that page's site could not be reached. Check the address, or send the picture's own address as photoUrl.",
            ImportFailure.BadStatus =>
                "the site answered with an error instead of the page. Check the address, or send the picture's own address as photoUrl.",
            _ => "that page could not be fetched. Send the picture's own address as photoUrl.",
        };

    private static string DescribePictureFailure(ImportImageFailure failure) =>
        failure switch
        {
            ImportImageFailure.NotAnAddress =>
                "the picture the page names is not a web address that can be fetched. Send another picture's address as photoUrl.",
            ImportImageFailure.BlockedAddress or ImportImageFailure.NotAllowedByRobots =>
                "the picture's address is private, leads somewhere private, or uses a port that is not the standard one, so it was not fetched. Send a picture on a public site.",
            ImportImageFailure.TooLarge =>
                "the picture is larger than 15 MB, or has too many pixels. Send a smaller one.",
            ImportImageFailure.TimedOut =>
                "the picture took too long to fetch. Try again, or send another address.",
            ImportImageFailure.Unreachable =>
                "the picture's site could not be reached. Check the address, or send another.",
            ImportImageFailure.BadStatus =>
                "the site answered with an error instead of the picture. Check the address, or send another.",
            ImportImageFailure.NotAnImage =>
                "what the address gave is not a picture, or is a damaged one. Send the address of the picture itself.",
            ImportImageFailure.Unsupported =>
                "the picture is not a JPEG, PNG, WebP or HEIC that can be used. Send another picture.",
            ImportImageFailure.TooSmall =>
                "the picture is under 200 pixels on its longest side. Send a larger one.",
            ImportImageFailure.StorageFull =>
                "the household is at its storage limit. Tell the person; no photo can be added until there is room.",
            _ => "the picture could not be copied. Try again, or send another address.",
        };
}
