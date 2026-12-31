using System.Text.Json;
using System.Text.Json.Nodes;

namespace KungFood.Web.Tests.ReleasedApps;

/// <summary>
/// What one schema says, with its references followed, its <c>allOf</c> parts put together and <c>null</c> taken out, however it was written.
/// </summary>
internal sealed class SchemaShape
{
    private static readonly string[] Words =
    [
        "description",
        "title",
        "example",
        "examples",
        "summary",
        "deprecated",
    ];

    private SchemaShape() { }

    /// <summary>The schema object the references end at, which tells a schema met again from a new one.</summary>
    public required JsonObject Node { get; init; }

    /// <summary>The name of the last schema referred to, if any.</summary>
    public required string? Name { get; init; }

    /// <summary>The keywords other than <c>properties</c> and <c>required</c>.</summary>
    public required IReadOnlyDictionary<string, JsonNode?> Keywords { get; init; }

    public required IReadOnlyDictionary<string, JsonObject> Properties { get; init; }

    public required IReadOnlyList<string> Required { get; init; }

    /// <summary>The types other than <c>null</c>, or nothing when the schema names none and lists no values.</summary>
    public required IReadOnlyList<string>? Types { get; init; }

    /// <summary>The listed values other than <c>null</c>, or nothing when there is no list.</summary>
    public required IReadOnlyList<JsonNode>? Values { get; init; }

    /// <summary>The forms of a <c>oneOf</c> or <c>anyOf</c> that has more than one besides <c>null</c>.</summary>
    public required IReadOnlyList<JsonObject> Forms { get; init; }

    public required bool TakesNull { get; init; }

    public bool IsUnlimited => Types is null && Forms.Count == 0;

    /// <summary>Reads a schema of the document.</summary>
    /// <param name="document">The document the schema's references point into.</param>
    /// <param name="schema">The schema to read.</param>
    /// <param name="combined">
    /// The schemas made so far of two that <c>allOf</c> parts both give, so that the same two make the same one.
    /// </param>
    public static SchemaShape Read(
        JsonObject document,
        JsonObject schema,
        Dictionary<(JsonObject, JsonObject), JsonObject> combined
    )
    {
        List<(string Keyword, JsonNode? Value)> said = [];
        var (node, name, takesNull, forms) = Gather(document, schema, said);
        var keywords = said.Where(s => s.Keyword is not ("properties" or "required"))
            .GroupBy(s => s.Keyword, s => s.Value)
            .ToDictionary(g => g.Key, g => Join(g.Key, DropRepeats(g), combined));
        var properties = said.Where(s => s.Keyword == "properties")
            .SelectMany(s => s.Value!.AsObject())
            .GroupBy(p => p.Key, p => (JsonNode?)p.Value)
            .ToDictionary(g => g.Key, g => Combine(DropRepeats(g), combined));
        var required = said.Where(s => s.Keyword == "required")
            .SelectMany(s => s.Value!.AsArray().Select(n => n!.GetValue<string>()))
            .Distinct()
            .ToList();

        var values = (keywords.GetValueOrDefault("enum") as JsonArray)?.ToList();
        // The generator lists null in a shared enum when any use of it is nullable, and writes that use as oneOf.
        var types = ReadTypes(keywords.GetValueOrDefault("type"))
            ?? values
                ?.Where(v => v is not null || name is null)
                .Select(NameType)
                .Distinct()
                .ToList();
        takesNull |= types?.Contains("null") == true;
        takesNull |= forms.Any(f => Read(document, f, combined).TakesNull);
        return new SchemaShape
        {
            Node = node,
            Name = name,
            Keywords = keywords,
            Properties = properties,
            Required = required,
            Types = types?.Where(t => t != "null").ToList(),
            Values = values?.OfType<JsonNode>().ToList(),
            Forms = forms,
            TakesNull = takesNull,
        };
    }

    /// <summary>Follows a schema to where it ends, adding every keyword met on the way and in its <c>allOf</c> parts.</summary>
    private static (JsonObject Node, string? Name, bool TakesNull, List<JsonObject> Forms) Gather(
        JsonObject document,
        JsonObject node,
        List<(string, JsonNode?)> said
    )
    {
        List<JsonObject> forms = [];
        string? name = null;
        var takesNull = false;
        while (true)
        {
            foreach (var (keyword, value) in node)
                if (
                    !Words.Contains(keyword)
                    && keyword is not ("$ref" or "oneOf" or "anyOf" or "allOf")
                )
                    said.Add((keyword, value));

            if (node["allOf"] is JsonArray all)
            {
                var parts = all.Select(p => Gather(document, p!.AsObject(), said)).ToList();
                takesNull |= parts.Count > 0 && parts.All(p => p.TakesNull);
                forms.AddRange(parts.SelectMany(p => p.Forms));
            }

            if (node["$ref"]?.GetValue<string>() is { } reference)
            {
                name = reference[(reference.LastIndexOf('/') + 1)..];
                node = DocumentReferences.FindTarget(document, reference);
                continue;
            }

            if ((node["oneOf"] ?? node["anyOf"]) is not JsonArray branches)
                break;
            var notNull = branches.Select(b => b!.AsObject()).Where(b => !IsOnlyNull(b)).ToList();
            takesNull |= notNull.Count < branches.Count;
            if (notNull.Count != 1)
            {
                forms.AddRange(notNull);
                break;
            }

            node = notNull[0];
        }

        return (node, name, takesNull, forms);
    }

    private static List<JsonNode?> DropRepeats(IEnumerable<JsonNode?> values)
    {
        List<JsonNode?> kept = [];
        foreach (var value in values)
            if (!kept.Any(k => JsonNode.DeepEquals(k, value)))
                kept.Add(value);
        return kept;
    }

    /// <summary>Makes one value of those that parts give for a keyword, so that a change to any of them still shows.</summary>
    private static JsonNode? Join(
        string keyword,
        List<JsonNode?> values,
        Dictionary<(JsonObject, JsonObject), JsonObject> combined
    )
    {
        if (values.Count == 1)
            return values[0];
        if (keyword == "type")
            return new JsonArray([
                .. values
                    .SelectMany(v => ReadTypes(v)!)
                    .Distinct()
                    .Select(t => JsonValue.Create(t)),
            ]);
        if (keyword is "items" or "additionalProperties" && values.All(v => v is JsonObject))
            return Combine(values, combined);
        return new JsonArray([.. values.Select(v => v?.DeepClone())]);
    }

    private static JsonObject Combine(
        List<JsonNode?> schemas,
        Dictionary<(JsonObject, JsonObject), JsonObject> combined
    ) =>
        schemas
            .Select(s => s!.AsObject())
            .Aggregate(
                (first, second) =>
                {
                    if (!combined.TryGetValue((first, second), out var both))
                        combined[(first, second)] = both = new JsonObject
                        {
                            ["allOf"] = new JsonArray(first.DeepClone(), second.DeepClone()),
                        };
                    return both;
                }
            );

    private static List<string>? ReadTypes(JsonNode? type) =>
        type switch
        {
            null => null,
            JsonArray many => [.. many.Select(t => t!.GetValue<string>())],
            _ => [type.GetValue<string>()],
        };

    private static string NameType(JsonNode? value) =>
        value?.GetValueKind() switch
        {
            null => "null",
            JsonValueKind.String => "string",
            JsonValueKind.True or JsonValueKind.False => "boolean",
            JsonValueKind.Array => "array",
            JsonValueKind.Object => "object",
            _ => value.ToJsonString().AsSpan().IndexOfAny('.', 'e', 'E') < 0 ? "integer" : "number",
        };

    private static bool IsOnlyNull(JsonObject schema) => ReadTypes(schema["type"]) is ["null"];
}
