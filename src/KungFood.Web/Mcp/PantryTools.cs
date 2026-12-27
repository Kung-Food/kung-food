using System.ComponentModel;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Pantry;
using KungFood.Web.Auth;
using KungFood.Web.Mcp.Inputs;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Wolverine;

namespace KungFood.Web.Mcp;

[McpServerToolType]
internal sealed class PantryTools(IMessageBus bus, IHttpContextAccessor http)
{
    public const string UpdateName = "update_pantry";

    [McpServerTool(
        Name = "get_pantry",
        Title = "Read the pantry",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.PantryOutput),
        UseStructuredContent = true
    )]
    [Description(
        "Reads the household's pantry: each location in the household's order with its items by name. Each item has its id, name, foodId "
            + "(absent for an own item, kept in the member's words), state (have, low or out), and any amount and use-by day. Read-only."
    )]
    public async Task<CallToolResult> GetPantry(
        [Description("A location's name, to read that one only. Leave out for the whole pantry.")]
            string? location = null,
        CancellationToken cancellationToken = default
    )
    {
        var read = await bus.InvokeAsync<Result<PantryView>>(
            new GetPantry(http.HttpContext!.GetCaller()),
            cancellationToken
        );
        if (read.IsFailed)
            return McpReply.Error(read.Errors[0].Message);
        if (string.IsNullOrWhiteSpace(location))
            return PantryReply.From(read.Value.Locations);

        PantryLocationView[] named =
        [
            .. read.Value.Locations.Where(l => PantryRules.IsSameName(l.Name, location.Trim())),
        ];
        if (named.Length > 0)
            return PantryReply.From(named);
        var there = read.Value.Locations.Select(l => l.Name).ToList();
        return McpReply.Error(
            there.Count == 0
                ? $"The pantry has no location \"{location}\", and none yet."
                : $"The pantry has no location \"{location}\"; it has {string.Join(", ", there)}."
        );
    }

    [McpServerTool(
        Name = UpdateName,
        Title = "Change the pantry",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.PantryUpdateOutput),
        UseStructuredContent = true
    )]
    [Authorize(Policy = McpAccessPolicy.ChangePantry)]
    [Description(
        "Changes the household's pantry. One call takes 1 to 100 entries, applied in order: add (an item, in a location), "
            + "set (change the state, amount or use-by day of an item, move it to another location, or link an own item to a catalogue food; "
            + "\"none\" clears an amount or a day), "
            + "remove (take an item off) and add_location. An entry that cannot be made is refused with a reason and the others still go on. "
            + "Read item ids from get_pantry. When something runs out, set it to out; remove only what should not be listed at all. "
            + "Give an amount only when the person stated it, never one you worked out. Make a location only when the person asked for it. "
            + "A name that is not a known food is kept as the person's words, and the answer may offer the food it looks like. "
            + "If any entry would remove an item and confirm is not true, nothing at all is changed and the answer names what would go. "
            + "Ask the person before sending confirm true."
    )]
    public async Task<CallToolResult> UpdatePantry(
        [Description("The entries, 1 to 100, applied in order.")]
            IReadOnlyList<PantryEntryInput?> changes,
        [Description(
            "True only when the person has agreed to the removals in this call. Default false."
        )]
            bool confirm = false,
        CancellationToken cancellationToken = default
    )
    {
        var update = await bus.InvokeAsync<Result<PantryUpdate>>(
            new UpdatePantry(
                http.HttpContext!.GetCaller(),
                [.. (changes ?? []).Select(ToEntry)],
                confirm
            ),
            cancellationToken
        );
        return update.HasError<PantryBatchSizeInvalid>()
                ? McpReply.Error(
                    $"A call takes 1 to {PantryBatch.MaxEntries} entries; send the changes in smaller calls."
                )
            : update.IsFailed ? McpReply.Error(update.Errors[0].Message)
            : PantryUpdateReply.From(update.Value);
    }

    private static PantryBatchEntry? ToEntry(PantryEntryInput? input) =>
        input is null
            ? null
            : new PantryBatchEntry(
                input.Action switch
                {
                    "add" => PantryBatchAction.Add,
                    "set" => PantryBatchAction.Set,
                    "remove" => PantryBatchAction.Remove,
                    "add_location" => PantryBatchAction.AddLocation,
                    _ => null,
                },
                input.Name,
                input.FoodId,
                input.Id,
                input.Location,
                input.State,
                input.Amount,
                input.UseBy,
                input.OtherFields?.ToDictionary(f => f.Key, f => ReadWritten(f.Value))
            );

    private static string? ReadWritten(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.String => value.GetString(),
            _ => value.GetRawText(),
        };
}
