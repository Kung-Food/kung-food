using Microsoft.AspNetCore.Authorization;

namespace KungFood.Web.Auth;

/// <summary>The request is signed in by a browser's session and not by the mobile app's token.</summary>
internal sealed class BrowserSessionRequirement : IAuthorizationRequirement;
