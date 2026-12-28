using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>The page the app opens on.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StartPage
{
    /// <summary>What to cook tonight.</summary>
    Tonight,

    /// <summary>The recipe list.</summary>
    Recipes,

    /// <summary>The shopping list.</summary>
    Shopping,
}
