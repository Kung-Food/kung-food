using System.Text;

namespace KungFood.Architecture.Tests;

/// <summary>Every decision record can be listed in the index that Generate-Decisions writes.</summary>
public class DecisionIndexRules
{
    private const string Form =
        "The file is named NNNN-title.md, its first line is \"# NNNN: Title\" and its third is \"Date: 2026-12-29. Area: pantry. Status: accepted.\" (doc/decisions/README.md).";

    /// <summary>The last number given by counting. Every later record has its issue's number.</summary>
    private const int LastCountedNumber = 220;
    private const int FirstIssueNumber = 655;

    [Test]
    [Arguments("# 0655: A title", "Date: 2026-12-29. Area: build, docs. Status: accepted.", true)]
    [Arguments("# 0655: A title", "Date: 2026-12-29. Status: accepted.", false)]
    [Arguments("# 0655: A title", "Date: 2026-12-29. Area: build. Status: done.", false)]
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
    public async Task The_status_ends_at_the_first_sentence_and_keeps_its_links()
    {
        var record = DecisionRecord.Parse(
            "0655b-a-title.md",
            "# 0655b: A title\n\nDate: 2026-12-29. Area: import. Status: accepted; its reading of robots.txt is superseded by [0162](0162-x.md). Built by issue 1.\n"
        );

        await Assert
            .That(record!.Status)
            .IsEqualTo("accepted; its reading of robots.txt is superseded by [0162](0162-x.md)");
        await Assert.That(record.ListFilesNamedInStatus()).IsEquivalentTo(["0162-x.md"]);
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
            .Because("a second record of one issue adds a letter: 0655b-title.md.");
    }

    [Test]
    public async Task A_new_decision_record_has_the_number_of_its_issue()
    {
        var counted = DecisionRecord
            .ReadAll()
            .Where(record =>
                int.Parse(record.Number[..4]) is > LastCountedNumber and < FirstIssueNumber
            )
            .Select(record => record.File);

        await Assert
            .That(counted)
            .IsEmpty()
            .Because("name a record by its issue's number, not by the next free one.");
    }

    [Test]
    public async Task Every_record_named_in_a_status_exists()
    {
        var files = DecisionRecord.ListFiles();
        var broken = DecisionRecord
            .ReadAll()
            .Where(record => record.ListFilesNamedInStatus().Except(files).Any())
            .Select(record => record.File);

        await Assert.That(broken).IsEmpty();
    }

    [Test]
    public async Task The_index_lists_every_decision_record()
    {
        var index = RenderIndex(DecisionRecord.ReadAll());

        if (Environment.GetEnvironmentVariable("WRITE_DECISIONS") == "1")
        {
            var artifacts = Path.Combine(SourceTree.Root, "artifacts");
            Directory.CreateDirectory(artifacts);
            await File.WriteAllTextAsync(Path.Combine(artifacts, "decisions.md"), index);
        }

        await Assert
            .That(DecisionRecord.ListFiles().Where(file => !index.Contains($"/{file}) |")))
            .IsEmpty();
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
