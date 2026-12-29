using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

/// <summary>One decision record as its file name, heading and third line tell it, with the files that line links to.</summary>
internal sealed partial record DecisionRecord(
    string File,
    string Number,
    string Title,
    string Area,
    string Status,
    IReadOnlyList<string> LinkedFiles
)
{
    private static readonly string Folder = Path.Combine(SourceTree.Root, "doc", "decisions");

    [GeneratedRegex(@"^(?<number>\d{4}[a-z]?)-[a-z0-9-]+\.md$")]
    private static partial Regex MatchFileName();

    [GeneratedRegex(@"^# (?<number>\d{4}[a-z]?): (?<title>\S.*)$")]
    private static partial Regex MatchHeading();

    [GeneratedRegex(
        @"^Date: (?<date>\d{4}-\d{2}-\d{2})\. Area: (?<area>[^\s.,][^.]*)\. Status: (?<status>((accepted|proposed)(?=[;.])|(partly )?superseded by \[).*?)\.(?=\s|$)"
    )]
    private static partial Regex MatchFacts();

    [GeneratedRegex(@"\]\((?<file>[^)\s#]+\.md)(#[^)]*)?\)")]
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
        var statusLine = lines.ElementAtOrDefault(2) ?? "";
        var facts = MatchFacts().Match(statusLine);
        if (
            !name.Success
            || !heading.Success
            || !facts.Success
            || !DateOnly.TryParseExact(facts.Groups["date"].Value, "yyyy-MM-dd", out _)
        )
            return null;

        var number = name.Groups["number"].Value;
        return heading.Groups["number"].Value == number
            ? new DecisionRecord(
                file,
                number,
                heading.Groups["title"].Value,
                facts.Groups["area"].Value,
                facts.Groups["status"].Value,
                [
                    .. MatchLinkedFile()
                        .Matches(statusLine)
                        .Select(m => m.Groups["file"].Value),
                ]
            )
            : null;
    }

    public static IReadOnlyList<DecisionRecord> ReadAll() =>
        [.. ListFiles().Select(file => Parse(file, ReadText(file))).OfType<DecisionRecord>()];
}
