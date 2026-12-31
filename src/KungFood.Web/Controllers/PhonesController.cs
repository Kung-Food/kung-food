using FluentResults;
using KungFood.Application.OAuth;
using KungFood.Contracts;
using KungFood.Domain.OAuth;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The phones a member is signed in on with the mobile app, which the member can sign out.</summary>
[ApiController]
[Route("/api/phones")]
[Authorize(Policy = BrowserSessionPolicy.Name)]
public sealed class PhonesController(IMessageBus bus) : ControllerBase
{
    /// <summary>Lists the signed-in member's own phones, the most recently used first.</summary>
    /// <remarks>A phone not used for a year is signed out and not listed. Never a token.</remarks>
    /// <response code="200">The member's phones.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The request is the mobile app's (`browser-session-needed`).</response>
    [HttpGet(Name = "ListPhones")]
    [ProducesResponseType<IReadOnlyList<PhoneDetail>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<PhoneDetail>>> List(
        CancellationToken cancellationToken
    ) =>
        Ok(
            (IReadOnlyList<PhoneDetail>)
                [
                    .. (
                        await bus.InvokeAsync<Result<IReadOnlyList<Phone>>>(
                            new ListPhones(User.GetAccountId()),
                            cancellationToken
                        )
                    ).Value.Select(p => p.ToDetail()),
                ]
        );

    /// <summary>Signs one of the member's own phones out.</summary>
    /// <remarks>The phone's tokens stop working at once, and it has to sign in again.</remarks>
    /// <param name="phoneId">The phone's id.</param>
    /// <response code="204">The phone is signed out.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The request is the mobile app's (`browser-session-needed`).</response>
    /// <response code="404">The member has no such phone (`no-such-phone`). Another member's reads the same.</response>
    [HttpDelete("{phoneId:guid}", Name = "SignOutPhone")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> SignOut(Guid phoneId, CancellationToken cancellationToken)
    {
        var ended = await bus.InvokeAsync<Result>(
            new SignOutPhone(User.GetAccountId(), phoneId),
            cancellationToken
        );
        return ended.IsSuccess
            ? NoContent()
            : NotFound(
                Problems.NoSuchPhone.CreateProblemDetails(
                    "You have no phone signed in with that id."
                )
            );
    }
}
