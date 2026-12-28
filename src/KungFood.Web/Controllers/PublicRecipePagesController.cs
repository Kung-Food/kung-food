using FluentResults;
using KungFood.Application.PublicCookbooks;
using KungFood.Application.PublicRecipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.PublicRecipes;
using KungFood.Web.PublicPages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>
/// The public page of one recipe, read by anyone with its link and no account: the token in the address is the only credential.
/// Every way of not being there is the same 404 page. They answer HEAD as GET, for the services that preview a link.
/// </summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[AllowAnonymous]
public sealed class PublicRecipePagesController(
    IMessageBus bus,
    PublicPageRenderer renderer,
    PublicPageSettings settings
) : ControllerBase
{
    /// <summary>Shows the recipe.</summary>
    /// <response code="200">The page, as HTML.</response>
    /// <response code="404">The link is unknown, was turned off, or its recipe was deleted: all the same 404 page.</response>
    [AcceptVerbs("GET", "HEAD", Route = "/r/{token}", Name = "ReadLinkedRecipe")]
    [ProducesResponseType<string>(StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType<string>(StatusCodes.Status404NotFound, "text/html")]
    public async Task<ActionResult<string>> ShowRecipe(
        string token,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<PublicRecipePage>>(
            new ReadLinkedRecipe(token, settings.Origin),
            cancellationToken
        );
        if (read.HasError<NoSuchPublicPage>())
            return await this.RenderNotFoundAsync(renderer);

        var (head, model) = PublicPageViews.BuildRecipePage(
            read.Value,
            PublicRecipeRules.BuildRecipePath(token),
            cookbookPath: null,
            settings.Origin
        );
        return await this.RenderPageAsync<RecipePage>(
            renderer,
            new() { [nameof(RecipePage.Head)] = head, [nameof(RecipePage.Model)] = model }
        );
    }

    /// <summary>Reads one sized copy of the recipe's photo.</summary>
    /// <response code="200">The image.</response>
    /// <response code="404">The link is unknown or turned off, or the recipe has no such photo that is ready: all the same 404 page.</response>
    [AcceptVerbs(
        "GET",
        "HEAD",
        Route = "/r/{token}/photo/{variant}",
        Name = "ReadLinkedRecipePhotoImage"
    )]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "image/avif", "image/webp")]
    [ProducesResponseType<string>(StatusCodes.Status404NotFound, "text/html")]
    public async Task<ActionResult> GetPhotoImage(
        string token,
        string variant,
        [FromQuery] string? v,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Blob>>(
            new ReadLinkedRecipePhotoImage(token, variant),
            cancellationToken
        );
        return read.HasError<NoSuchPublicPage>()
            ? await this.RenderNotFoundAsync(renderer)
            : this.SendPhoto(read.Value);
    }

    /// <summary>Any other address under <c>/r/</c> is the same 404 page, and does not fall through to the app.</summary>
    /// <response code="404">The 404 page.</response>
    [AcceptVerbs("GET", "HEAD", Route = "/r/{**rest}", Name = "ReadNoLinkedRecipe")]
    [ProducesResponseType<string>(StatusCodes.Status404NotFound, "text/html")]
    public async Task<ActionResult<string>> ShowNotFound(string? rest) =>
        await this.RenderNotFoundAsync(renderer);
}
