using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

/// <summary>
/// The roadmap stays cheap to read: short lines, one file per item, and a state in the index that
/// follows from the item's lists.
/// </summary>
public partial class RoadmapRules
{
    private const int MaxLineLength = 300;

    private static readonly string PlansDirectory = Path.Combine(SourceTree.Root, "doc", "plans");

    private static readonly string IndexFile = Path.Combine(PlansDirectory, "08-roadmap.md");

    [GeneratedRegex(@"^\d-\d+-.+\.md$")]
    private static partial Regex MatchItemFileName();

    [GeneratedRegex(@"^\d+\. \[[^\]]+\]\(roadmap/([^)\s]+)\)\. (Built|Partly built|Not built)\.$")]
    private static partial Regex MatchIndexLine();

    [Test]
    public async Task The_detectors_recognise_what_they_look_for()
    {
        await Assert.That(MatchItemFileName().IsMatch("3-1-pantry.md")).IsTrue();
        await Assert.That(MatchItemFileName().IsMatch("0-checks-and-decisions.md")).IsFalse();
        await Assert
            .That(MatchIndexLine().IsMatch("1. [Pantry](roadmap/3-1-pantry.md). Partly built."))
            .IsTrue();
        await Assert
            .That(
                MatchIndexLine()
                    .IsMatch("1. [Pantry](roadmap/3-1-pantry.md). Partly built, no photos.")
            )
            .IsFalse();
        await Assert.That(ReadState("## Built\n\n- a\n")).IsEqualTo("Built");
        await Assert
            .That(ReadState("## Built\n\n- a\n\n## Not built\n\n- b\n"))
            .IsEqualTo("Partly built");
        await Assert.That(ReadState("## Built\n\n## Not built\n\n- b\n")).IsEqualTo("Not built");
        await Assert
            .That(ReadState("## Built\n\n### Part\n\n- a\n\n## Not checked\n\n- b\n"))
            .IsEqualTo("Built");
    }

    [Test]
    public async Task No_line_of_the_roadmap_is_too_long()
    {
        var tooLong = ListRoadmapFiles()
            .SelectMany(path =>
                File.ReadAllLines(path)
                    .Select((line, index) => (Line: line, Number: index + 1))
                    .Where(l => l.Line.Length > MaxLineLength)
                    .Select(l =>
                        $"{Path.GetRelativePath(SourceTree.Root, path)}:{l.Number} ({l.Line.Length})"
                    )
            )
            .ToList();

        await Assert
            .That(tooLong)
            .IsEmpty()
            .Because(
                $"a roadmap line holds one fact in at most {MaxLineLength} characters; split these: {string.Join(", ", tooLong)}"
            );
    }

    [Test]
    public async Task The_index_gives_every_item_the_state_its_lists_have()
    {
        var expected = Directory
            .EnumerateFiles(Path.Combine(PlansDirectory, "roadmap"), "*.md")
            .Where(path => MatchItemFileName().IsMatch(Path.GetFileName(path)))
            .Select(path => $"{Path.GetFileName(path)}: {ReadState(File.ReadAllText(path))}")
            .ToList();
        var indexed = File.ReadAllLines(IndexFile)
            .Select(line => MatchIndexLine().Match(line))
            .Where(match => match.Success)
            .Select(match => $"{match.Groups[1].Value}: {match.Groups[2].Value}")
            .ToList();

        await Assert
            .That(expected)
            .IsNotEmpty()
            .Because("no item found in doc/plans/roadmap; the rule below would pass vacuously.");
        await Assert
            .That(indexed.Order())
            .IsEquivalentTo(expected.Order())
            .Because(
                "each file of doc/plans/roadmap has one line in doc/plans/08-roadmap.md, \"N. [Title](roadmap/file.md). State.\", "
                    + "and the state is Built with only a Built list, Not built with only a Not built list, Partly built with both. "
                    + $"Missing or wrong in the index: {string.Join(", ", expected.Except(indexed))}. "
                    + $"In the index only: {string.Join(", ", indexed.Except(expected))}"
            );
    }

    private static IEnumerable<string> ListRoadmapFiles() =>
        Directory.EnumerateFiles(Path.Combine(PlansDirectory, "roadmap"), "*.md").Append(IndexFile);

    /// <summary>Gives the state an item file's Built and Not built lists add up to.</summary>
    private static string ReadState(string text) =>
        (HasListItem(text, "Built"), HasListItem(text, "Not built")) switch
        {
            (true, true) => "Partly built",
            (true, false) => "Built",
            (false, true) => "Not built",
            _ => "no Built or Not built list",
        };

    private static bool HasListItem(string text, string heading) =>
        text.Split('\n')
            .SkipWhile(line => line.TrimEnd() != $"## {heading}")
            .Skip(1)
            .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
            .Any(line => line.StartsWith("- ", StringComparison.Ordinal));
}
