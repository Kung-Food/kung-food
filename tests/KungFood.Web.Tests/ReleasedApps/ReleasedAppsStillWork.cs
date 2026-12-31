using System.Text.Json.Nodes;
using KungFood.Web.Hosting;

namespace KungFood.Web.Tests.ReleasedApps;

/// <summary>Checks the current API against the kept copies of what released apps use.</summary>
public class ReleasedAppsStillWork
{
    private const string NoApp = "No app is released yet: src/web/released-apps has no copy.";

    private static readonly string Current = Path.Combine(FindRoot(), "src", "web", "openapi.json");
    private static readonly string Kept = Path.Combine(FindRoot(), "src", "web", "released-apps");

    private static async Task<JsonObject> ReadDocumentAsync(string file) =>
        JsonNode.Parse(await File.ReadAllTextAsync(file))!.AsObject();

    private static async Task<Dictionary<string, JsonObject>> ReadCopiesAsync()
    {
        var files = Directory.Exists(Kept) ? Directory.GetFiles(Kept, "*.json") : [];
        if (files.Length == 0)
            Skip.Test(NoApp);
        var copies = new Dictionary<string, JsonObject>();
        foreach (var file in files)
            copies[Path.GetFileNameWithoutExtension(file)] = await ReadDocumentAsync(file);
        return copies;
    }

    private static JsonObject CreateCopy(string field = "name") =>
        JsonNode
            .Parse(
                $$"""
                { "paths": { "/api/{{field}}": { "get": { "responses": { "200": { "description": "It." } } } } } }
                """
            )!
            .AsObject();

    private static async Task ExpectProblems(
        Dictionary<string, JsonObject> copies,
        int oldestApp,
        int current,
        params string[] expected
    ) =>
        await Assert
            .That(string.Join("\n", ReleasedAppCopies.ListProblems(copies, oldestApp, current)))
            .IsEqualTo(string.Join("\n", expected));

    [Test]
    public async Task Nothing_a_released_app_uses_has_changed_under_it()
    {
        var findings = ReleasedAppCopies.FindBreaks(
            await ReadCopiesAsync(),
            await ReadDocumentAsync(Current)
        );

        await Assert
            .That(findings)
            .IsEmpty()
            .Because(
                "these break a released app:\n"
                    + string.Join("\n", findings)
                    + "\nUndo the change, keep the old and the new for a while, or drop the app: raise ApiLevels.OldestApp and delete its copy."
            );
    }

    [Test]
    public async Task The_kept_copies_are_of_the_apps_that_are_supported()
    {
        var problems = ReleasedAppCopies.ListProblems(
            await ReadCopiesAsync(),
            ApiLevels.OldestApp,
            ApiLevels.Current
        );

        await Assert.That(problems).IsEmpty().Because(string.Join("\n", problems));
    }

    [Test]
    public async Task The_oldest_supported_level_is_not_above_the_current_one()
    {
        int[] levels = [ApiLevels.OldestApp, ApiLevels.Current];

        await Assert.That(levels[0]).IsLessThanOrEqualTo(levels[1]);
    }

    [Test]
    public async Task Copies_from_the_oldest_level_to_the_current_one_are_in_order() =>
        await ExpectProblems(new() { ["2"] = CreateCopy(), ["4"] = CreateCopy() }, 2, 4);

    [Test]
    [Arguments("first")]
    [Arguments("01")]
    public async Task A_copy_not_named_for_a_level_is_refused(string name) =>
        await ExpectProblems(
            new() { ["1"] = CreateCopy(), [name] = CreateCopy() },
            1,
            1,
            $"released-apps/{name}.json: the name is not a level, which is a whole number."
        );

    [Test]
    [Arguments(1)]
    [Arguments(3)]
    public async Task The_lowest_copy_must_be_of_the_oldest_supported_level(int oldestApp) =>
        await ExpectProblems(
            new() { ["2"] = CreateCopy() },
            oldestApp,
            3,
            $"The lowest copy in released-apps is of level 2 and ApiLevels.OldestApp is {oldestApp}. Keep a copy for each supported app, or raise ApiLevels.OldestApp and delete the copy of the app that is dropped."
        );

    [Test]
    public async Task A_copy_above_the_current_level_is_refused() =>
        await ExpectProblems(
            new() { ["1"] = CreateCopy(), ["2"] = CreateCopy() },
            1,
            1,
            "released-apps/2.json: above ApiLevels.Current, which is 1."
        );

    [Test]
    [Arguments("{ }")]
    [Arguments("""{ "paths": { } }""")]
    [Arguments("""{ "paths": { "/api/x": { "parameters": [ ] } } }""")]
    public async Task A_copy_that_holds_no_operation_is_refused(string copy) =>
        await ExpectProblems(
            new() { ["1"] = JsonNode.Parse(copy)!.AsObject() },
            1,
            1,
            "released-apps/1.json: there is no operation in paths."
        );

    [Test]
    public async Task Every_copy_is_checked_and_its_level_named()
    {
        var copies = new Dictionary<string, JsonObject>
        {
            ["2"] = CreateCopy("newer"),
            ["1"] = CreateCopy(),
        };

        var newerGone = ReleasedAppCopies.FindBreaks(copies, CreateCopy());
        var bothGone = ReleasedAppCopies.FindBreaks(copies, CreateCopy("another"));

        await Assert
            .That(string.Join("\n", newerGone))
            .IsEqualTo("level 2: GET /api/newer: the operation is gone.");
        await Assert
            .That(string.Join("\n", bothGone))
            .IsEqualTo(
                "level 1: GET /api/name: the operation is gone.\nlevel 2: GET /api/newer: the operation is gone."
            );
    }

    [Test]
    public async Task The_document_we_serve_can_be_read_and_breaks_nothing_of_itself()
    {
        var current = await ReadDocumentAsync(Current);

        await Assert
            .That(BreakingApiChanges.Find(current, current.DeepClone().AsObject()))
            .IsEmpty();
    }
}
