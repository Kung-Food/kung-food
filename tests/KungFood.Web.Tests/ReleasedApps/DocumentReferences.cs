using System.Text.Json.Nodes;

namespace KungFood.Web.Tests.ReleasedApps;

/// <summary>Follows the <c>$ref</c> pointers inside one API document.</summary>
internal static class DocumentReferences
{
    /// <summary>Returns the object itself, or the one of the document that it refers to.</summary>
    public static JsonObject Resolve(JsonObject document, JsonObject node)
    {
        while (node["$ref"]?.GetValue<string>() is { } reference)
            node = FindTarget(document, reference);
        return node;
    }

    /// <summary>Finds what a pointer such as <c>#/components/schemas/Thing</c> names, and throws when there is nothing there.</summary>
    public static JsonObject FindTarget(JsonObject document, string reference)
    {
        JsonNode? found = reference.StartsWith("#/", StringComparison.Ordinal) ? document : null;
        foreach (var part in reference.Split('/').Skip(1))
            found = (found as JsonObject)?[part.Replace("~1", "/").Replace("~0", "~")];
        return found as JsonObject
            ?? throw new InvalidOperationException($"The document has nothing at {reference}.");
    }
}
