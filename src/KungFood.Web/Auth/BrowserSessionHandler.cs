using Microsoft.AspNetCore.Authorization;

namespace KungFood.Web.Auth;

/// <summary>Refuses a request the mobile app's token signed in.</summary>
internal sealed class BrowserSessionHandler : AuthorizationHandler<BrowserSessionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        BrowserSessionRequirement requirement
    )
    {
        if (context.User.IsSignedInByPhone())
            context.Fail(new AuthorizationFailureReason(this, "Needs a browser."));
        else if (context.User.FindAccountId() is not null)
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
