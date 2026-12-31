namespace KungFood.Contracts;

/// <summary>What this server is, so that an app can tell whether it works here. It holds no version.</summary>
/// <param name="Product">Always <c>kung-food</c>, which tells a Kung Food server from a wrong address.</param>
/// <param name="ApiLevel">Goes up when the API gains something an app will need, or loses something it used.</param>
/// <param name="OldestAppLevel">The lowest level an app may be written for and still work here.</param>
public sealed record ServerDetail(string Product, int ApiLevel, int OldestAppLevel);
