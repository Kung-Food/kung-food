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

    private static readonly string ItemsDirectory = Path.Combine(PlansDirectory, "roadmap");

    private static readonly string IndexFile = Path.Combine(PlansDirectory, "08-roadmap.md");

    private static readonly string[] FilesThatAreNotItems =
    [
        "README.md",
        "0-checks-and-decisions.md",
    ];

    [GeneratedRegex(@"^## (?:Phase (\d+):)?")]
    private static partial Regex MatchPhase();

    [GeneratedRegex(@"^\s*(?:\d+\.|[-*] .*\]\(roadmap/)")]
    private static partial Regex MatchIndexEntry();

    [GeneratedRegex(@"^(\d+)\. \[[^\]]+\]\(roadmap/([^)\s]+)\)\. (.+)\.$")]
    private static partial Regex MatchIndexLine();

    [GeneratedRegex(@"^(\d+-\d+)-[^/]+\.md$")]
    private static partial Regex MatchItemFileName();

    [GeneratedRegex(
        @"^(- .+|## (Built|Not built|Not checked)|### (?!(?i:built|not built|not checked)$).+)$"
    )]
    private static partial Regex MatchItemLine();

    [GeneratedRegex(@"^\s*(?:#|[-*] |\d+\. )")]
    private static partial Regex MatchHeadingOrListLine();

    [Test]
    [Arguments("## Built\n\n- a\n", "Built")]
    [Arguments("## Built\n\n- a\n\n## Not built\n\n- b\n", "Partly built")]
    [Arguments("## Built\n\n## Not built\n\n- b\n", "Not built")]
    [Arguments("## Built\n\n### Part\n\n- a\n\n## Not checked\n\n- b\n", "Built")]
    [Arguments("## Not checked\n\n- b\n", "without a Built or Not built list")]
    public async Task The_state_follows_from_the_lists(string text, string state)
    {
        await Assert.That(ReadState(text.Split('\n'))).IsEqualTo(state);
    }

    [Test]
    [Arguments("## Not Built")]
    [Arguments("### Not built")]
    [Arguments("* a fact")]
    [Arguments("1. a fact")]
    [Arguments("  - a fact")]
    public async Task A_line_the_state_would_miss_is_reported(string line)
    {
        await Assert.That(ListUnreadableLines(["# Item", "## Built", "- a", line])).IsNotEmpty();
    }

    [Test]
    [Arguments("# Built")]
    [Arguments("### Built")]
    [Arguments("- a fact")]
    public async Task A_list_above_the_first_state_heading_is_reported(string line)
    {
        await Assert
            .That(ListUnreadableLines(["# Item", "Phase 1.", line, "## Not built", "- b"]))
            .IsNotEmpty();
    }

    [Test]
    [Arguments("5. [Feed](roadmap/2-5-feed.md). Built", "5. [Feed](roadmap/2-5-feed.md). Built")]
    [Arguments("5. [Feed](roadmap/2-5-feed.md). Built.", "2-5 2-5-feed.md: Built")]
    [Arguments("- [Feed](roadmap/2-5-feed.md). Built.", "- [Feed](roadmap/2-5-feed.md). Built.")]
    public async Task An_index_entry_of_another_form_is_read_as_it_stands(string line, string entry)
    {
        await Assert.That(ReadIndex(["## Phase 2: Plan", line])).IsEquivalentTo([entry]);
    }

    [Test]
    public async Task No_line_of_the_roadmap_is_too_long()
    {
        var tooLong = ListItemsAndNotes()
            .Append(IndexFile)
            .SelectMany(path =>
                File.ReadAllLines(path)
                    .Select((line, index) => (line.Length, Number: index + 1))
                    .Where(line => line.Length > MaxLineLength)
                    .Select(line =>
                        $"{Path.GetRelativePath(SourceTree.Root, path)}:{line.Number} ({line.Length})"
                    )
            );

        await Assert
            .That(tooLong)
            .IsEmpty()
            .Because(
                $"a roadmap line holds one fact in at most {MaxLineLength} characters; split it."
            );
    }

    [Test]
    public async Task Every_line_of_an_items_lists_can_be_read()
    {
        var unreadable = ListItemFiles()
            .SelectMany(path =>
                ListUnreadableLines(File.ReadAllLines(path))
                    .Select(line => $"{Path.GetFileName(path)}: {line}")
            );

        await Assert
            .That(unreadable)
            .IsEmpty()
            .Because(
                "an item file is a title and plain text, then only \"## Built\", \"## Not built\", \"## Not checked\", \"### \" headings and \"- \" lines."
            );
    }

    [Test]
    public async Task The_index_has_one_line_for_every_item_with_its_number_and_state()
    {
        var items = ListItemFiles()
            .Select(path =>
            {
                var name = Path.GetRelativePath(ItemsDirectory, path).Replace('\\', '/');
                return $"{MatchItemFileName().Match(name).Groups[1].Value} {name}: {ReadState(File.ReadAllLines(path))}";
            })
            .ToList();
        var indexed = ReadIndex(File.ReadAllLines(IndexFile)).ToList();

        await Assert
            .That(items)
            .IsNotEmpty()
            .Because("no item found in doc/plans/roadmap; the rule below would pass vacuously.");
        await Assert
            .That(items.Except(indexed))
            .IsEmpty()
            .Because(
                "doc/plans/08-roadmap.md needs the line \"N. [Title](roadmap/P-N-name.md). State.\" under Phase P for these; the state is Built, Partly built or Not built, as the item's lists say. A file that is not an item goes in FilesThatAreNotItems."
            );
        await Assert
            .That(indexed.Except(items))
            .IsEmpty()
            .Because("these lines of doc/plans/08-roadmap.md match no item file and its state.");
        await Assert
            .That(
                indexed
                    .GroupBy(line => line.Split(' ')[0])
                    .Where(g => g.Count() > 1)
                    .Select(g => string.Join(" and ", g))
            )
            .IsEmpty()
            .Because("two lines of doc/plans/08-roadmap.md have the same number; renumber one.");
    }

    private static IEnumerable<string> ListItemsAndNotes() =>
        Directory.EnumerateFiles(ItemsDirectory, "*.md", SearchOption.AllDirectories);

    private static IEnumerable<string> ListItemFiles() =>
        ListItemsAndNotes()
            .Where(path =>
                !FilesThatAreNotItems.Contains(Path.GetRelativePath(ItemsDirectory, path))
            );

    /// <summary>Reads each item line of the index as "phase-number file: state", or as it stands when it has another form.</summary>
    private static IEnumerable<string> ReadIndex(IEnumerable<string> lines)
    {
        var phase = "";
        foreach (var line in lines)
        {
            if (MatchPhase().Match(line) is { Success: true } heading)
            {
                phase = heading.Groups[1].Value;
            }
            else if (MatchIndexEntry().IsMatch(line))
            {
                yield return MatchIndexLine().Match(line) is { Success: true } item
                    ? $"{phase}-{item.Groups[1].Value} {item.Groups[2].Value}: {item.Groups[3].Value}"
                    : line;
            }
        }
    }

    private static IEnumerable<string> ListUnreadableLines(IReadOnlyList<string> lines)
    {
        var introduction = lines
            .Skip(1)
            .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
            .ToList();
        return
        [
            .. introduction.Where(line => MatchHeadingOrListLine().IsMatch(line)),
            .. lines
                .Skip(1 + introduction.Count)
                .Where(line => line.Length > 0 && !MatchItemLine().IsMatch(line)),
        ];
    }

    /// <summary>Gives the state an item's Built and Not built lists add up to.</summary>
    private static string ReadState(IEnumerable<string> lines)
    {
        var heading = "";
        var listed = new HashSet<string>();
        foreach (var line in lines)
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                heading = line[3..];
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                listed.Add(heading);
            }
        }

        return (listed.Contains("Built"), listed.Contains("Not built")) switch
        {
            (true, true) => "Partly built",
            (true, false) => "Built",
            (false, true) => "Not built",
            _ => "without a Built or Not built list",
        };
    }
}
