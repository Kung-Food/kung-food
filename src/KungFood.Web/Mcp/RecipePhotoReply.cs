using KungFood.Application.RecipePhotos;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class RecipePhotoReply
{
    public static CallToolResult From(RecipePhotoCopied copied, string origin)
    {
        var recipeUrl = $"{origin}/recipes/{copied.RecipeId}";
        var replaced = copied.Replaced ? ", in place of the one it had" : "";
        return McpReply.Success(
            $"The recipe \"{copied.Title}\" (id {copied.RecipeId}) has a new photo from {copied.From.AbsoluteUri}{replaced}. It is being prepared and shows in the app in a moment. You have not seen it, so ask the person to check it at {recipeUrl}.",
            new RecipePhotoOutput(
                copied.RecipeId,
                copied.Title,
                copied.Replaced,
                copied.From.AbsoluteUri,
                recipeUrl
            )
        );
    }
}
