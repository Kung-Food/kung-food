using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace KungFood.Web.Tests.ReleasedApps;

/// <summary>Finds what has changed in the API that an app built for the kept document can no longer live with.</summary>
internal static partial class BreakingApiChanges
{
    private static readonly string[] Methods =
    [
        "get",
        "put",
        "post",
        "delete",
        "options",
        "head",
        "patch",
        "trace",
        "query",
    ];

    private static readonly string[] ComparedMediaKeywords = ["schema", "itemSchema"];

    private static readonly string[] MediaWords = ["description", "summary", "example", "examples"];

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex MatchPathParameter();

    /// <summary>Lists each breaking change once, as a sentence that names the operation, the place in it and the change.</summary>
    public static IReadOnlyList<string> Find(JsonObject kept, JsonObject now)
    {
        var schemas = new SchemaComparison(kept, now);
        var current = now["paths"]!
            .AsObject()
            .ToLookup(p => BlankParameters(p.Key), p => (Path: p.Key, Item: p.Value!.AsObject()));
        foreach (var (path, item, method) in ListOperations(kept))
        {
            var operation = $"{method.ToUpperInvariant()} {path}";
            // ASP.NET writes one address twice when two methods name its parameter differently.
            var found = current[BlankParameters(path)]
                .OrderByDescending(p => p.Path == path)
                .FirstOrDefault(p => p.Item[method] is not null);
            if (found.Item?[method] is not JsonObject after)
            {
                schemas.Report(operation, "the operation is gone");
                continue;
            }

            var before = item[method]!.AsObject();
            CompareParameters(
                schemas,
                ListParameters(kept, path, item, before),
                ListParameters(now, found.Path, found.Item, after),
                operation
            );
            CompareRequestBody(
                schemas,
                ResolveOptional(kept, before["requestBody"]),
                ResolveOptional(now, after["requestBody"]),
                operation
            );
            CompareResponses(schemas, kept, before, now, after, operation);
        }

        return [.. schemas.Findings.Distinct()];
    }

    /// <summary>Lists the operations of a document, in the order it writes them.</summary>
    public static IEnumerable<(string Path, JsonObject Item, string Method)> ListOperations(
        JsonObject document
    ) =>
        from path in document["paths"] as JsonObject ?? []
        let item = path.Value!.AsObject()
        from member in item
        where Methods.Contains(member.Key)
        select (path.Key, item, member.Key);

    private static string BlankParameters(string path) => MatchPathParameter().Replace(path, "{}");

    private static JsonObject? ResolveOptional(JsonObject document, JsonNode? node) =>
        node is JsonObject found ? DocumentReferences.Resolve(document, found) : null;

    /// <summary>Lists an operation's parameters, a path parameter by its place in the path and any other by its name.</summary>
    private static Dictionary<(string In, string Key), JsonObject> ListParameters(
        JsonObject document,
        string path,
        JsonObject item,
        JsonObject operation
    )
    {
        var places = MatchPathParameter().Matches(path).Select(m => m.Value[1..^1]).ToList();
        var parameters = new Dictionary<(string, string), JsonObject>();
        foreach (var holder in new[] { item, operation })
        foreach (var listed in holder["parameters"] as JsonArray ?? [])
        {
            var parameter = DocumentReferences.Resolve(document, listed!.AsObject());
            var location = parameter["in"]!.GetValue<string>();
            var name = parameter["name"]!.GetValue<string>();
            var key = location switch
            {
                "path" => places.IndexOf(name).ToString(),
                "header" => name.ToLowerInvariant(),
                _ => name,
            };
            parameters[(location, key)] = parameter;
        }

        return parameters;
    }

    private static void CompareParameters(
        SchemaComparison schemas,
        Dictionary<(string In, string Key), JsonObject> before,
        Dictionary<(string In, string Key), JsonObject> after,
        string operation
    )
    {
        foreach (var (key, old) in before)
        {
            var place = NameParameter(operation, old);
            if (!after.TryGetValue(key, out var current))
            {
                schemas.Report(place, "gone");
                continue;
            }

            if (IsRequired(current) && !IsRequired(old))
                schemas.Report(place, "now required");
            CompareWriting(schemas, old, current, place);
            schemas.CompareOptional(old["schema"], current["schema"], SchemaDirection.Sent, place);
        }

        foreach (var (key, added) in after)
            if (key.In != "path" && !before.ContainsKey(key) && IsRequired(added))
                schemas.Report(NameParameter(operation, added), "new and required");
    }

    /// <summary>Compares how a parameter is put into a request.</summary>
    private static void CompareWriting(
        SchemaComparison schemas,
        JsonObject before,
        JsonObject after,
        string place
    )
    {
        var old = ReadWriting(before);
        var current = ReadWriting(after);
        if (old.Style != current.Style)
            schemas.Report(place, "style changed");
        if (old.Explode != current.Explode)
            schemas.Report(place, "explode changed");
    }

    /// <summary>Reads a parameter's <c>style</c> and <c>explode</c>, or what OpenAPI takes them to be when not written.</summary>
    private static (string Style, bool Explode) ReadWriting(JsonObject parameter)
    {
        var style = parameter["style"]?.GetValue<string>()
            ?? (parameter["in"]!.GetValue<string>() is "query" or "cookie" ? "form" : "simple");
        return (style, parameter["explode"]?.GetValue<bool>() ?? style == "form");
    }

    private static string NameParameter(string operation, JsonObject parameter) =>
        $"{operation}: {parameter["in"]} parameter {parameter["name"]}";

    private static bool IsRequired(JsonObject holder) =>
        holder["required"]?.GetValue<bool>() == true;

    private static void CompareRequestBody(
        SchemaComparison schemas,
        JsonObject? before,
        JsonObject? after,
        string operation
    )
    {
        var place = $"{operation}: request body";
        if (before is null)
        {
            if (after is not null && IsRequired(after))
                schemas.Report(place, "now required");
            return;
        }

        if (after is null)
        {
            schemas.Report(place, "gone");
            return;
        }

        if (IsRequired(after) && !IsRequired(before))
            schemas.Report(place, "now required");
        var current = after["content"] as JsonObject ?? [];
        foreach (var (type, media) in before["content"] as JsonObject ?? [])
            if (current[type] is JsonObject still)
                CompareMedia(
                    schemas,
                    media!.AsObject(),
                    still,
                    SchemaDirection.Sent,
                    $"{operation}: request {type}"
                );
            else
                schemas.Report($"{operation}: request {type}", "no longer taken");
    }

    private static void CompareMedia(
        SchemaComparison schemas,
        JsonObject before,
        JsonObject after,
        SchemaDirection direction,
        string place
    )
    {
        schemas.CompareOptional(before["schema"], after["schema"], direction, $"{place} body");
        schemas.CompareOptional(
            before["itemSchema"],
            after["itemSchema"],
            direction,
            $"{place} item"
        );
        foreach (var keyword in before.Union(after).Select(m => m.Key).Distinct())
            if (
                !ComparedMediaKeywords.Contains(keyword)
                && !MediaWords.Contains(keyword)
                && !JsonNode.DeepEquals(before[keyword], after[keyword])
            )
                schemas.Report(place, $"{keyword} changed");
    }

    private static void CompareResponses(
        SchemaComparison schemas,
        JsonObject kept,
        JsonObject before,
        JsonObject now,
        JsonObject after,
        string operation
    )
    {
        var old = before["responses"] as JsonObject ?? [];
        var current = after["responses"] as JsonObject ?? [];
        foreach (var (status, response) in old.Where(r => IsSuccess(r.Key)))
        {
            var place = $"{operation}: answer {status}";
            if (ResolveOptional(now, current[status]) is not { } still)
            {
                schemas.Report(place, "gone");
                continue;
            }

            if (
                ResolveOptional(kept, response)!["content"] is not JsonObject { Count: > 0 } content
            )
                continue;
            if (still["content"] is not JsonObject { Count: > 0 } remaining)
            {
                schemas.Report(place, "no longer has a body");
                continue;
            }

            foreach (var (type, media) in content)
                if (remaining[type] is JsonObject same)
                    CompareMedia(
                        schemas,
                        media!.AsObject(),
                        same,
                        SchemaDirection.Read,
                        $"{place} {type}"
                    );
                else
                    schemas.Report($"{place} {type}", "gone");
        }

        foreach (var (status, _) in current.Where(r => IsSuccess(r.Key) && !old.ContainsKey(r.Key)))
            schemas.Report($"{operation}: answer {status}", "new");
    }

    private static bool IsSuccess(string status) => status is ['1' or '2' or '3', ..];
}
