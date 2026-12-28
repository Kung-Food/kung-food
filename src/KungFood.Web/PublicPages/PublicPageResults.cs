using KungFood.Domain.Blobs;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web.PublicPages;

/// <summary>What the public pages of cookbooks and recipes answer with: a page, a photo, or the one 404 page.</summary>
internal static class PublicPageResults
{
    private const string Html = "text/html; charset=utf-8";

    /// <summary>Answers a page with the headers of a public page.</summary>
    public static async Task<ContentResult> RenderPageAsync<TComponent>(
        this ControllerBase controller,
        PublicPageRenderer renderer,
        Dictionary<string, object?> parameters
    )
        where TComponent : IComponent
    {
        PublicPageHeaders.Apply(controller.Response, page: true);
        return controller.Content(await renderer.RenderAsync<TComponent>(parameters), Html);
    }

    /// <summary>Answers the 404 page, which is never cached.</summary>
    public static async Task<ContentResult> RenderNotFoundAsync(
        this ControllerBase controller,
        PublicPageRenderer renderer
    )
    {
        PublicPageHeaders.Apply(controller.Response, page: true, gone: true);
        controller.Response.StatusCode = StatusCodes.Status404NotFound;
        return controller.Content(await renderer.RenderAsync<NotFoundPage>([]), Html);
    }

    /// <summary>Answers a photo, kept for a year by the reader alone.</summary>
    public static FileContentResult SendPhoto(this ControllerBase controller, Blob photo)
    {
        PublicPageHeaders.Apply(controller.Response, page: false);
        controller.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return controller.File(photo.Content, photo.ContentType);
    }
}
