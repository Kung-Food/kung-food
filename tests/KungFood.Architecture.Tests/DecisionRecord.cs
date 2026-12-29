using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

/// <summary>What the index says of one decision record, read from the file's name, heading and third line.</summary>
internal sealed partial record DecisionRecord(
    string File,
    string Number,
    string Title,
    string Area,
    string Status
)
{
    private static readonly string Folder = Path.Combine(SourceTree.Root, "doc", "decisions");

    [GeneratedRegex(@"^(?<number>\d{4}[a-z]?)-[a-z0-9-]+\.md$")]
    private static partial Regex MatchFileName();

    [GeneratedRegex(@"^# (?<number>\d{4}[a-z]?): (?<title>\S.*)$")]
    private static partial Regex MatchHeading();

    [GeneratedRegex(
        @"^Date: \d{4}-\d{2}-\d{2}\. Area: (?<area>[^.]+)\. Status: (?<status>(accepted|proposed|superseded by|partly superseded by).*?)\.(?=\s|$)"
    )]
    private static partial Regex MatchFacts();

    [GeneratedRegex(@"\]\((?<file>[^)\s]+\.md)\)")]
    private static partial Regex MatchLinkedFile();

    /// <summary>Lists every Markdown file of doc/decisions except its README, by name.</summary>
    public static IReadOnlyList<string> ListFiles() =>
        [
            .. Directory
                .EnumerateFiles(Folder, "*.md")
                .Select(path => Path.GetFileName(path))
                .Where(name => name != "README.md")
                .Order(StringComparer.Ordinal),
        ];

    public static string ReadText(string file) =>
        System.IO.File.ReadAllText(Path.Combine(Folder, file));

    /// <summary>Reads a record, or returns null when its name, heading or third line is not in the agreed form.</summary>
    public static DecisionRecord? Parse(string file, string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var name = MatchFileName().Match(file);
        var heading = MatchHeading().Match(lines[0]);
        var facts = MatchFacts().Match(lines.ElementAtOrDefault(2) ?? "");
        if (!name.Success || !heading.Success || !facts.Success)
            return null;

        var number = name.Groups["number"].Value;
        return heading.Groups["number"].Value == number
            ? new DecisionRecord(
                file,
                number,
                heading.Groups["title"].Value,
                facts.Groups["area"].Value,
                facts.Groups["status"].Value
            )
            : null;
    }

    public static IReadOnlyList<DecisionRecord> ReadAll() =>
        [.. ListFiles().Select(file => Parse(file, ReadText(file))).OfType<DecisionRecord>()];

    /// <summary>Lists the files the status links to, such as the record that supersedes this one.</summary>
    public IReadOnlyList<string> ListFilesNamedInStatus() =>
        [.. MatchLinkedFile().Matches(Status).Select(match => match.Groups["file"].Value)];
}
