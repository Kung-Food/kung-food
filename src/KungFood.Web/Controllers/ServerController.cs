using KungFood.Contracts;
using KungFood.Web.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web.Controllers;

/// <summary>Says what this server is, to anyone who asks.</summary>
[ApiController]
[Route("/api/server")]
public sealed class ServerController : ControllerBase
{
    /// <summary>Says that this is a Kung Food server and which apps work with it, so an app can ask before anyone signs in.</summary>
    /// <response code="200">The product and the API levels.</response>
    [HttpGet(Name = "GetServer")]
    [AllowAnonymous]
    [ProducesResponseType<ServerDetail>(StatusCodes.Status200OK)]
    public ActionResult<ServerDetail> GetServer()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(
            new ServerDetail(
                Product: "kung-food",
                ApiLevel: ApiLevels.Current,
                OldestAppLevel: ApiLevels.OldestApp
            )
        );
    }
}
