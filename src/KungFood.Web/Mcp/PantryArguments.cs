using System.Text.Json;
using System.Text.Json.Nodes;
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

        var entries = JsonArray.Create(changes)!;
        foreach (var entry in entries.OfType<JsonObject>())
        {
            var numbers = entry.Where(f => f.Value?.GetValueKind() == JsonValueKind.Number);
            foreach (var (name, number) in numbers.ToList())
                entry[name] = number!.ToJsonString();
        }
        arguments["changes"] = JsonSerializer.SerializeToElement(entries);
    }
}
