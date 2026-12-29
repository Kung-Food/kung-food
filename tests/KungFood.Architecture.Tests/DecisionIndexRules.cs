using System.Text;

namespace KungFood.Architecture.Tests;

/// <summary>Every decision record can be listed in the index that Generate-Decisions writes.</summary>
public class DecisionIndexRules
{
    private const string Form =
        "The file is named NNNN-title.md, its first line is \"# NNNN: Title\" and its third is \"Date: 2026-12-29. Area: pantry. Status: accepted.\" (doc/decisions/README.md).";

    /// <summary>The numbers a branch that still counts would take next; the issues with these numbers are closed.</summary>
    private const int FirstRefusedNumber = 222;
    private const int LastRefusedNumber = 240;

    [Test]
    [Arguments("# 0655: A title", "Date: 2026-12-29. Area: build, docs. Status: accepted.", true)]
    [Arguments("# 0655: A title", "Date: 2026-12-29. Status: accepted.", false)]
    [Arguments("# 0655: A title", "Date: 2026-12-29. Area: build. Status: done.", false)]
    [Arguments("# 0655: A title", "Date: 2026-12-29. Area: build. Status: acceptedish.", false)]
    [Arguments("# 0655: A title", "Date: 2026-13-45. Area: build. Status: accepted.", false)]
    [Arguments("# 0655: A title", "Date: 2026-12-29. Area:  . Status: accepted.", false)]
    [Arguments("# 0655: A title", "Date: 2026-12-29. Area: a. Status: superseded by 0700.", false)]
    [Arguments(
        "# 0655: A title",
        "Date: 2026-12-29. Area: a. Status: superseded by [0700](0700-b.md).",
        true
    )]
    [Arguments(
        "# 0655: A title",
        "Date: 2026-12-29. Area: a. Status: superseded by [0700](0700-b).",
        false
    )]
    [Arguments(
        "# 0655: A title",
        "Date: 2026-12-29. Area: a. Status: accepted; its undo is superseded by 0700.",
        false
    )]
    [Arguments("# 0656: A title", "Date: 2026-12-29. Area: build. Status: accepted.", false)]
    [Arguments("# A title", "Date: 2026-12-29. Area: build. Status: accepted.", false)]
    public async Task The_reader_accepts_only_the_agreed_form(
        string heading,
        string facts,
        bool accepted
    )
    {
        var record = DecisionRecord.Parse("0655-a-title.md", $"{heading}\n\n{facts}\n");

        await Assert.That(record is not null).IsEqualTo(accepted);
    }

    [Test]
    public async Task The_status_ends_at_the_first_sentence_and_the_whole_line_is_read_for_links()
    {
        var record = DecisionRecord.Parse(
            "0655b-a-title.md",
            "# 0655b: A title\n\nDate: 2026-12-29. Area: import. Status: accepted; its reading of robots.txt is superseded by [0162](0162-x.md). See [0163](0163-y.md#why) and [a plan](../plans/z.md).\n"
        );

        await Assert
            .That(record!.Status)
            .IsEqualTo("accepted; its reading of robots.txt is superseded by [0162](0162-x.md)");
        await Assert.That(record.LinkedFiles).IsEquivalentTo(["0162-x.md", "0163-y.md"]);
    }

    [Test]
    public async Task Every_decision_record_has_a_number_a_title_an_area_and_a_status()
    {
        var files = DecisionRecord.ListFiles();
        var unreadable = files.Except(DecisionRecord.ReadAll().Select(record => record.File));

        await Assert.That(files).IsNotEmpty();
        await Assert
            .That(unreadable)
            .IsEmpty()
            .Because($"these files cannot be listed in the index. {Form}");
    }

    [Test]
    public async Task No_two_decision_records_share_a_number()
    {
        var shared = DecisionRecord
            .ReadAll()
            .GroupBy(record => record.Number)
            .Where(group => group.Count() > 1)
            .SelectMany(group => group.Select(record => record.File));

        await Assert
            .That(shared)
            .IsEmpty()
            .Because("a record whose number is taken adds a letter: 0655b-title.md.");
    }

    [Test]
    public async Task No_decision_record_has_the_next_free_number()
    {
        var counted = DecisionRecord
            .ReadAll()
            .Where(record =>
                int.Parse(record.Number[..4]) is >= FirstRefusedNumber and <= LastRefusedNumber
            )
            .Select(record => record.File);

        await Assert
            .That(counted)
            .IsEmpty()
            .Because("name a record by its issue's number, not by the next free one.");
    }

    [Test]
    public async Task Every_record_linked_from_a_status_line_is_another_that_exists()
    {
        var files = DecisionRecord.ListFiles();
        var broken = DecisionRecord
            .ReadAll()
            .Where(record =>
                record.LinkedFiles.Any(file => file == record.File || !files.Contains(file))
            )
            .Select(record => record.File);

        await Assert
            .That(broken)
            .IsEmpty()
            .Because("the third line of each links to a record that is not in doc/decisions.");
    }

    [Test]
    public async Task The_index_groups_the_records_by_their_first_area()
    {
        var index = RenderIndex([
            new("0002-b.md", "0002", "B | b", "pantry, web app", "accepted", []),
            new("0003-c.md", "0003", "C", "import", "superseded by [0002](0002-b.md)", []),
        ]);

        await Assert
            .That(index[index.IndexOf("## ", StringComparison.Ordinal)..])
            .IsEqualTo(
                """
                ## import

                | No. | Title | Areas | Status |
                |---|---|---|---|
                | [0003](../doc/decisions/0003-c.md) | C | import | superseded by [0002](../doc/decisions/0002-b.md) |

                ## pantry

                | No. | Title | Areas | Status |
                |---|---|---|---|
                | [0002](../doc/decisions/0002-b.md) | B \| b | pantry, web app | accepted |

                """.ReplaceLineEndings("\n")
            );
    }

    /// <summary>Writes artifacts/decisions.md when Generate-Decisions asks for it.</summary>
    [Test]
    public async Task The_index_can_be_written()
    {
        if (Environment.GetEnvironmentVariable("WRITE_DECISIONS") != "1")
            return;

        var artifacts = Path.Combine(SourceTree.Root, "artifacts");
        Directory.CreateDirectory(artifacts);
        await File.WriteAllTextAsync(
            Path.Combine(artifacts, "decisions.md"),
            RenderIndex(DecisionRecord.ReadAll())
        );
    }

    private static string RenderIndex(IReadOnlyList<DecisionRecord> records)
    {
        var text = new StringBuilder(
            "<!-- Written by `./build.ps1 Generate-Decisions` from doc/decisions. Not committed. -->\n\n# Decisions\n"
        );
        var areas = records
            .GroupBy(record => record.Area.Split(',')[0])
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var area in areas)
        {
            text.Append(
                $"\n## {area.Key}\n\n| No. | Title | Areas | Status |\n|---|---|---|---|\n"
            );
            foreach (var record in area)
                text.Append(
                    $"| [{record.Number}]({LinkFromArtifacts(record.File)}) | {record.Title.Replace("|", "\\|")} | {record.Area} | {record.Status.Replace("](", $"]({LinkFromArtifacts("")}")} |\n"
                );
        }
        return text.ToString();
    }

    private static string LinkFromArtifacts(string file) => $"../doc/decisions/{file}";
}
