using System.ComponentModel;
using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Web.Auth;
using KungFood.Web.Hosting;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Wolverine;

namespace KungFood.Web.Mcp;

[McpServerToolType]
internal sealed class RecipePhotoTools(
    IMessageBus bus,
    IHttpContextAccessor http,
    IConfiguration configuration
)
{
    [McpServerTool(
        Name = "set_recipe_photo",
        Title = "Set a recipe's photo",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = true,
        OutputSchemaType = typeof(Outputs.RecipePhotoOutput),
        UseStructuredContent = true
    )]
    [Authorize(Policy = McpAccessPolicy.ChangeRecipes)]
    [Description(
        "Gives a recipe its photo from the web, copied into Kung Food. Send photoUrl, the picture's own address, or pageUrl, a recipe page whose own photo is used. "
            + "A recipe has one photo: replacing it needs confirm true, only after the person has agreed, because the old photo cannot be brought back. Nothing else in the recipe changes. "
            + "The picture must be a JPEG, PNG, WebP or HEIC of at most 15 MB and at least 200 pixels on its longest side. "
            + "You cannot send a photo the person attached to this conversation: they add it in the app, on the recipe's page. Set only a photo the person has agreed to."
    )]
    public async Task<CallToolResult> SetRecipePhoto(
        [Description("The recipe's id, as search_recipes gives it.")] string id,
        [Description(
            "The picture's own address, http or https. Send photoUrl or pageUrl, not both."
        )]
            string? photoUrl = null,
        [Description(
            "A recipe page's address, http or https; the photo the page names for its recipe is used. Send photoUrl or pageUrl, not both."
        )]
            string? pageUrl = null,
        [Description("True to replace a photo the recipe already has.")] bool confirm = false,
        CancellationToken cancellationToken = default
    )
    {
        if (!Guid.TryParse(id, out var recipeId))
            return McpReply.Error(
                "Nothing was changed: id must be a recipe id such as the ones search_recipes gives. Use search_recipes to find one."
            );
        var isPage = !string.IsNullOrWhiteSpace(pageUrl);
        if (isPage != string.IsNullOrWhiteSpace(photoUrl))
            return McpReply.Error(
                isPage
                    ? "Send photoUrl or pageUrl, not both. Nothing was changed."
                    : "Send photoUrl or pageUrl. Nothing was changed."
            );

        var copied = await bus.InvokeAsync<Result<RecipePhotoCopied>>(
            new CopyRecipePhoto(
                http.HttpContext!.GetCaller(),
                recipeId,
                (isPage ? pageUrl : photoUrl)!,
                isPage,
                confirm
            ),
            cancellationToken
        );
        return copied.IsFailed
            ? McpReply.Error(RecipePhotoRefusals.DescribeRefusal(copied.Errors[0]))
            : RecipePhotoReply.From(copied.Value, PublicOrigin.From(configuration));
    }
}
