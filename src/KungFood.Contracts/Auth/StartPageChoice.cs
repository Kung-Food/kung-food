using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A choice of the page the app opens on.</summary>
/// <param name="StartPage">The page.</param>
public sealed record StartPageChoice([property: JsonRequired] StartPage StartPage);
