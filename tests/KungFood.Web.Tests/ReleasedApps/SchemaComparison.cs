using System.Text.Json.Nodes;

namespace KungFood.Web.Tests.ReleasedApps;

/// <summary>Compares schemas of the kept document with those of the current one, and notes what breaks.</summary>
internal sealed class SchemaComparison(JsonObject kept, JsonObject now)
{
    private static readonly string[] ComparedKeywords = ["type", "enum", "items"];

    private readonly HashSet<(JsonObject, JsonObject, SchemaDirection)> _open = [];
    private readonly Dictionary<(JsonObject, JsonObject), JsonObject> _combined = [];
    private List<string> _findings = [];

    public IReadOnlyList<string> Findings => _findings;

    /// <summary>Notes one finding.</summary>
    public void Report(string place, string change) => _findings.Add($"{place}: {change}.");

    /// <summary>Compares a schema that either document may not have.</summary>
    public void CompareOptional(
        JsonNode? before,
        JsonNode? after,
        SchemaDirection direction,
        string place
    )
    {
        if (before is JsonObject old && after is JsonObject current)
            Compare(old, current, direction, place);
        else if (before is not null && after is null)
            Report(place, "no longer described");
        else if (before is null && after is not null && direction == SchemaDirection.Sent)
            Report(place, "now limited by a schema");
        else if (before is not null && !JsonNode.DeepEquals(before, after))
            Report(place, "schema changed");
    }

    private void Compare(
        JsonObject before,
        JsonObject after,
        SchemaDirection direction,
        string place,
        bool compareNull = true
    )
    {
        var old = SchemaShape.Read(kept, before, _combined);
        var current = SchemaShape.Read(now, after, _combined);
        // Before the schema is known to be met again: a field that refers back to its own type has a null of its own.
        if (compareNull)
            CompareNull(old, current, direction, place);
        var pair = (old.Node, current.Node, direction);
        if (!_open.Add(pair))
            return;

        var oldHasForms = old.Forms.Count > 0;
        var currentHasForms = current.Forms.Count > 0;
        if (oldHasForms || currentHasForms)
            CompareForms(old, current, direction, place);
        if (oldHasForms == currentHasForms)
        {
            CompareTypes(old, current, direction, place);
            CompareValues(old, current, direction, place);
            CompareFields(old, current, direction, place);
            CompareOptional(
                old.Keywords.GetValueOrDefault("items"),
                current.Keywords.GetValueOrDefault("items"),
                direction,
                place + "[]"
            );
        }
        else if (HasFields(oldHasForms ? old : current))
            CompareFields(old, current, direction, place);

        CompareOtherKeywords(old, current, direction, place);
        _open.Remove(pair);
    }

    private static bool HasFields(SchemaShape shape) =>
        shape.Properties.Count > 0 || shape.Required.Count > 0;

    private void CompareNull(
        SchemaShape old,
        SchemaShape current,
        SchemaDirection direction,
        string place
    )
    {
        // A schema that limits nothing is reported for its type.
        if (old.IsUnlimited || current.IsUnlimited || old.TakesNull == current.TakesNull)
            return;
        if (direction == SchemaDirection.Sent && old.TakesNull)
            Report(place, "no longer takes null");
        else if (direction == SchemaDirection.Read && current.TakesNull)
            Report(place, "may now be null");
    }

    private void CompareTypes(
        SchemaShape old,
        SchemaShape current,
        SchemaDirection direction,
        string place
    )
    {
        if (direction == SchemaDirection.Sent)
        {
            if (current.Types is null)
                return;
            if (old.Types is null)
                Report(place, $"now takes only {string.Join(" or ", current.Types)}");
            else
                foreach (var type in old.Types.Where(t => !IsAmong(t, current.Types)))
                    Report(place, $"no longer takes {type}");
        }
        else if (old.Types is not null)
        {
            if (current.Types is null)
            {
                if (current.Forms.Count == 0)
                    Report(place, "may now be of any type");
            }
            else
                foreach (var type in current.Types.Where(t => !IsAmong(t, old.Types)))
                    Report(place, $"may now be {type}");
        }
    }

    private static bool IsAmong(string type, IReadOnlyList<string> types) =>
        types.Contains(type) || (type == "integer" && types.Contains("number"));

    private void CompareValues(
        SchemaShape old,
        SchemaShape current,
        SchemaDirection direction,
        string place
    )
    {
        if (direction == SchemaDirection.Sent)
        {
            if (current.Values is null)
                return;
            if (old.Values is null)
                Report(place, "now takes only the listed values");
            else
                foreach (var value in old.Values.Where(v => !Holds(current.Values, v)))
                    Report(place, $"no longer takes the value {value.ToJsonString()}");
        }
        else if (old.Values is not null)
        {
            if (current.Values is null)
                Report(place, "no longer limited to the listed values");
            else
                foreach (var value in current.Values.Where(v => !Holds(old.Values, v)))
                    Report(place, $"may now be the value {value.ToJsonString()}");
        }
    }

    private static bool Holds(IReadOnlyList<JsonNode> values, JsonNode value) =>
        values.Any(v => JsonNode.DeepEquals(v, value));

    private void CompareFields(
        SchemaShape old,
        SchemaShape current,
        SchemaDirection direction,
        string place
    )
    {
        foreach (var (name, schema) in old.Properties)
            if (current.Properties.TryGetValue(name, out var still))
                Compare(schema, still, direction, $"{place}.{name}");
            else
                Report($"{place}.{name}", "gone");

        if (direction == SchemaDirection.Sent)
            foreach (var name in current.Required.Except(old.Required))
                Report($"{place}.{name}", "now required");
        else
            foreach (var name in old.Required.Except(current.Required))
                if (!old.Properties.ContainsKey(name) || current.Properties.ContainsKey(name))
                    Report($"{place}.{name}", "no longer always there");
    }

    private void CompareForms(
        SchemaShape old,
        SchemaShape current,
        SchemaDirection direction,
        string place
    )
    {
        IReadOnlyList<JsonObject> before = old.Forms.Count > 0 ? old.Forms : [old.Node];
        IReadOnlyList<JsonObject> after = current.Forms.Count > 0 ? current.Forms : [current.Node];
        if (direction == SchemaDirection.Sent)
        {
            for (var i = 0; i < before.Count; i++)
                if (!after.Any(form => Fits(before[i], form, direction)))
                    Report(place, $"no longer takes the form {NameForm(kept, before[i], i)}");
        }
        else
        {
            for (var i = 0; i < after.Count; i++)
                if (!before.Any(form => Fits(form, after[i], direction)))
                    Report(place, $"may now take the form {NameForm(now, after[i], i)}");
        }
    }

    private bool Fits(JsonObject before, JsonObject after, SchemaDirection direction)
    {
        var findings = _findings;
        _findings = [];
        Compare(before, after, direction, "", compareNull: false);
        var fits = _findings.Count == 0;
        _findings = findings;
        return fits;
    }

    private string NameForm(JsonObject document, JsonObject form, int index) =>
        SchemaShape.Read(document, form, _combined).Name ?? $"{index + 1}";

    private void CompareOtherKeywords(
        SchemaShape old,
        SchemaShape current,
        SchemaDirection direction,
        string place
    )
    {
        foreach (var keyword in old.Keywords.Keys.Union(current.Keywords.Keys))
        {
            if (
                ComparedKeywords.Contains(keyword)
                || (keyword == "default" && direction == SchemaDirection.Read)
            )
                continue;
            var before = old.Keywords.GetValueOrDefault(keyword);
            var after = current.Keywords.GetValueOrDefault(keyword);
            // A dictionary's values are a schema, which may refer to one that changed.
            if (
                keyword == "additionalProperties"
                && before is JsonObject first
                && after is JsonObject second
            )
                Compare(first, second, direction, place + "{}");
            else if (!JsonNode.DeepEquals(before, after))
                Report(place, $"{keyword} changed");
        }
    }
}
