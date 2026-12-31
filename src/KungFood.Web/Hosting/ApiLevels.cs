namespace KungFood.Web.Hosting;

/// <summary>The levels of the API that tell an app whether it works with this server.</summary>
internal static class ApiLevels
{
    /// <summary>
    /// The level of this API. Raise it in the pull request that adds something the app will call, or removes something it used; once per release is enough.
    /// </summary>
    public const int Current = 1;

    /// <summary>The oldest level an app may be written for. Raise it when something an older app uses goes.</summary>
    public const int OldestApp = 1;
}
