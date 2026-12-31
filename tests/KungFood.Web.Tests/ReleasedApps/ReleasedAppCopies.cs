using System.Globalization;
using System.Text.Json.Nodes;

namespace KungFood.Web.Tests.ReleasedApps;

/// <summary>The kept copies of what released apps use, each named for the level its app was written for.</summary>
internal static class ReleasedAppCopies
{
    private const string Folder = "released-apps";

    /// <summary>Lists what is wrong with the set of copies, whatever the current API looks like.</summary>
    public static IReadOnlyList<string> ListProblems(
        IReadOnlyDictionary<string, JsonObject> copies,
        int oldestApp,
        int current
    )
    {
        List<string> problems = [];
        List<int> levels = [];
        foreach (var (name, copy) in ListByLevel(copies))
        {
            var file = $"{Folder}/{name}.json";
            if (ReadLevel(name) is not { } level)
                problems.Add($"{file}: the name is not a level, which is a whole number.");
            else
            {
                levels.Add(level);
                if (level > current)
                    problems.Add($"{file}: above ApiLevels.Current, which is {current}.");
            }

            if (!BreakingApiChanges.ListOperations(copy).Any())
                problems.Add($"{file}: there is no operation in paths.");
        }

        if (levels.Count > 0 && levels.Min() != oldestApp)
            problems.Add(
                $"The lowest copy in {Folder} is of level {levels.Min()} and ApiLevels.OldestApp is {oldestApp}. Keep a copy for each supported app, or raise ApiLevels.OldestApp and delete the copy of the app that is dropped."
            );
        return problems;
    }

    /// <summary>Lists what the current API breaks for each copy, each finding headed by the copy's level.</summary>
    public static IReadOnlyList<string> FindBreaks(
        IReadOnlyDictionary<string, JsonObject> copies,
        JsonObject current
    ) =>
        [
            .. ListByLevel(copies)
                .SelectMany(c =>
                    BreakingApiChanges
                        .Find(c.Value, current)
                        .Select(finding => $"level {c.Key}: {finding}")
                ),
        ];

    private static IEnumerable<KeyValuePair<string, JsonObject>> ListByLevel(
        IReadOnlyDictionary<string, JsonObject> copies
    ) =>
        copies
            .OrderBy(c => ReadLevel(c.Key) ?? int.MaxValue)
            .ThenBy(c => c.Key, StringComparer.Ordinal);

    private static int? ReadLevel(string name) =>
        int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var level)
        && level.ToString(CultureInfo.InvariantCulture) == name
            ? level
            : null;
}
