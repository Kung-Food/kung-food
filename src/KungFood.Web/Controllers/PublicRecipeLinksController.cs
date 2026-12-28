using FluentResults;
using KungFood.Application.PublicRecipes;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Domain.PublicRecipes;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The household's side of a recipe's public page: turning it on and off and reading its link.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/recipes/{recipeId:guid}/public-link")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class PublicRecipeLinksController(IMessageBus bus) : ControllerBase
{
    /// <summary>Reads the public link of a recipe of the household.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The link's path and when it was made; both are null when the public page is off.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpGet(Name = "GetPublicRecipeLink")]
    [ProducesResponseType<PublicRecipeLinkStatus>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PublicRecipeLinkStatus>> Get(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<PublicRecipeLink?>>(
            new GetPublicRecipeLink(HttpContext.GetCaller(), recipeId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ConvertToStatus()) : ToRefusal(read);
    }

    /// <summary>Turns the recipe's public page on.</summary>
    /// <remarks>Any member may. A page that is on answers the link it has, so two members turning it on at once get the same one. Anyone who has the link can read the recipe with no account. The link does not expire; turning the page off ends it, and turning it on again makes a new one.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The link's path and when it was made.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it. A recipe of another household is the same response, also when it is shared with this one.</response>
    [HttpPut(Name = "TurnOnPublicRecipeLink")]
    [ProducesResponseType<PublicRecipeLinkStatus>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PublicRecipeLinkStatus>> TurnOn(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var turnedOn = await bus.InvokeAsync<Result<PublicRecipeLink>>(
            new TurnOnPublicRecipeLink(HttpContext.GetCaller(), recipeId),
            cancellationToken
        );
        return turnedOn.IsSuccess ? Ok(turnedOn.Value.ConvertToStatus()) : ToRefusal(turnedOn);
    }

    /// <summary>Turns the recipe's public page off.</summary>
    /// <remarks>The page and its photo are not found at once. A page that is off stays off.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="204">The public page is off.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpDelete(Name = "TurnOffPublicRecipeLink")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> TurnOff(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var turnedOff = await bus.InvokeAsync<Result>(
            new TurnOffPublicRecipeLink(HttpContext.GetCaller(), recipeId),
            cancellationToken
        );
        return turnedOff.IsSuccess ? NoContent() : ToRefusal(turnedOff);
    }

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            NoSuchRecipe => StatusCode(
                Problems.NoSuchRecipe.Status,
                Problems.NoSuchRecipe.CreateProblemDetails(
                    "There is no recipe with that id in this household."
                )
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
