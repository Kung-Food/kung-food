using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

/// <summary>
/// Rewrites a JSON number in an entry of <c>update_pantry</c> as its digits, before the arguments are bound. A converter would do it too,
/// but the published schema would no longer say that the field is a string.
/// </summary>
internal static class PantryArguments
{
    public static void WriteNumbersAsText(CallToolRequestParams? call)
    {
        if (
            call is not { Name: PantryTools.UpdateName, Arguments: { } arguments }
            || !arguments.TryGetValue("changes", out var changes)
            || changes.ValueKind != JsonValueKind.Array
        )
            return;

        arguments["changes"] = JsonSerializer.SerializeToElement(
            changes.EnumerateArray().Select(WriteEntry).ToList()
        );
    }

    private static object? WriteEntry(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object)
            return entry;
        Dictionary<string, object?> fields = [];
        foreach (var field in entry.EnumerateObject())
            fields[field.Name] =
                field.Value.ValueKind == JsonValueKind.Number
                    ? field.Value.GetRawText()
                    : field.Value;
        return fields;
    }
}
