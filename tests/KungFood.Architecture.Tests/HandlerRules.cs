namespace KungFood.Architecture.Tests;

public class HandlerRules
{
    private const string SingleHandler =
        "using Wolverine.Attributes;\n\nnamespace Sample;\n\n[WolverineHandler]\npublic static class PinNoteHandler\n{\n    public static void Handle(PinNote command) { }\n}\n";

    [Test]
    public async Task Handlers_are_found_where_they_exist()
    {
        var handlers = HandlerSource.FindHandlerFiles();

        await Assert
            .That(handlers)
            .IsNotEmpty()
            .Because(
                "The scan found no handler anywhere, so the handler rules below would pass on nothing."
            );
        await Assert.That(HandlerSource.IsHandlerFile(SingleHandler)).IsTrue();
        await Assert
            .That(
                HandlerSource.IsHandlerFile(
                    "public static class Names\n{\n    public static string Handle = \"x\";\n}\n"
                )
            )
            .IsFalse();
    }

    [Test]
    public async Task Only_KungFood_Interactors_declares_handlers_in_src()
    {
        var misplaced = HandlerSource
            .FindHandlerFiles()
            .Select(file => file.Path)
            .Where(path => path.StartsWith("src/", StringComparison.Ordinal))
            .Where(path =>
                !path.StartsWith(HandlerSource.InteractorsFolder, StringComparison.Ordinal)
            );

        await Assert
            .That(misplaced)
            .IsEmpty()
            .Because(
                "Handlers live in KungFood.Interactors, in <Slice>/<Area>Handlers.cs. Transports, Application and data sources only send messages or define them."
            );
    }

    [Test]
    public async Task Every_handler_class_carries_WolverineHandler()
    {
        var unmarked = HandlerSource
            .FindHandlerFiles()
            .Where(file => !HandlerSource.CarriesWolverineHandler(file.Text))
            .Select(file => file.Path);

        await Assert
            .That(unmarked)
            .IsEmpty()
            .Because(
                "Mark each handler class [WolverineHandler] so discovery never depends on a naming convention."
            );
        await Assert.That(HandlerSource.CarriesWolverineHandler(SingleHandler)).IsTrue();
    }

    [Test]
    public async Task A_handler_class_is_named_for_its_job_in_the_plural()
    {
        var misnamed = HandlerSource
            .FindHandlerFiles()
            .SelectMany(file =>
                TypeDeclarations
                    .ReadTopLevelDeclarations(file.Text)
                    .Where(type =>
                        type.Kind == "class"
                        && !type.Name.EndsWith("Handlers", StringComparison.Ordinal)
                    )
                    .Select(type => $"{file.Path}: {type.Name}")
            );

        await Assert
            .That(misnamed)
            .IsEmpty()
            .Because(
                "Name a handler class <Area>Handlers for the one job it holds, with one Handle per message. Do not write a class per message."
            );
        await Assert
            .That(
                TypeDeclarations
                    .ReadTopLevelDeclarations(SingleHandler)
                    .Single()
                    .Name.EndsWith("Handlers", StringComparison.Ordinal)
            )
            .IsFalse();
    }

    [Test]
    public async Task A_message_has_one_handler()
    {
        var handled = HandlerSource
            .FindHandlerFiles()
            .Where(file =>
                file.Path.StartsWith(HandlerSource.InteractorsFolder, StringComparison.Ordinal)
            )
            .SelectMany(file => HandlerSource.ListHandledMessages(file.Text))
            .ToList();
        var repeated = handled.GroupBy(message => message).Where(g => g.Count() > 1);

        await Assert.That(handled).IsNotEmpty();
        await Assert
            .That(repeated.Select(g => g.Key))
            .IsEmpty()
            .Because(
                "A message is handled once. Wolverine gives each handler of a message its own queue, and can refuse to invoke the message."
            );
        await Assert
            .That(HandlerSource.ListHandledMessages(SingleHandler).Single())
            .IsEqualTo("PinNote");
    }

    [Test]
    [Arguments("Handle(PinNote command)")]
    [Arguments("HandleAsync(PinNote command, CancellationToken token)")]
    [Arguments("Consume(PinNote command)")]
    [Arguments("Handle(KungFood.Application.Notes.PinNote command)")]
    [Arguments("Handle([NotBody] PinNote command)")]
    public async Task A_handled_message_is_found_however_the_method_is_written(string method) =>
        await Assert
            .That(HandlerSource.ListHandledMessages($"public static void {method}").Single())
            .IsEqualTo("PinNote");

    [Test]
    public async Task No_code_calls_a_handler_class_by_name()
    {
        var ours = HandlerSource
            .FindHandlerFiles()
            .SelectMany(file => TypeDeclarations.ReadTopLevelDeclarations(file.Text))
            .Select(type => type.Name)
            .ToHashSet();
        var calls = SourceTree
            .ReadCSharpFiles("src")
            .SelectMany(file =>
                HandlerSource
                    .ListHandlerClassCalls(file.Text)
                    .Where(ours.Contains)
                    .Select(name => $"{file.Path}: {name}")
            );

        await Assert
            .That(calls)
            .IsEmpty()
            .Because(
                "A handler is reached through the message bus. What two handler classes share goes in an internal helper class of its slice."
            );
        await Assert
            .That(HandlerSource.ListHandlerClassCalls("await PinHandlers.PinAsync(note);").Single())
            .IsEqualTo("PinHandlers");
    }
}
