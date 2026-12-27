using System.Text;
using KungFood.Application.Pantry;
using KungFood.Domain.Pantry;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class PantryUpdateReply
{
    public static CallToolResult From(PantryUpdate update)
    {
        var results = update
            .Outcomes.Select((o, i) => BuildResult(i + 1, o))
            .Where(r => update.Applied || r.Result == "refused")
            .ToList();
        var output = new PantryUpdateOutput(
            update.Applied && results.Any(r => r.Result is "added" or "changed" or "removed"),
            !update.Applied,
            results,
            [
                .. update.WouldRemove.Select(i => new PantryRemovalOutput(
                    i.Stock.Id,
                    i.Name,
                    i.Location
                )),
            ],
            update.Locations
        );
        return McpReply.Success(FormatText(output), output);
    }

    private static PantryChangeResultOutput BuildResult(int position, PantryBatchOutcome outcome)
    {
        var item = outcome.Item is { } found
            ? PantryReply.BuildItem(found.Stock, found.Name)
            : null;
        var (result, message) = outcome.Status switch
        {
            PantryBatchStatus.Added => (
                "added",
                $"Added {item!.Name} to {outcome.Item!.Location}: {PantryReply.FormatDetails(item)}."
            ),
            PantryBatchStatus.Changed => (
                "changed",
                $"Changed {item!.Name} in {outcome.Item!.Location}: {PantryReply.FormatDetails(item)}."
            ),
            PantryBatchStatus.Unchanged => (
                "unchanged",
                item is null
                    ? "This entry changed nothing."
                    : $"This entry changed nothing: {item.Name} in {outcome.Item!.Location} is {PantryReply.FormatDetails(item)}."
            ),
            PantryBatchStatus.Removed => (
                "removed",
                $"Removed {item!.Name} from {outcome.Item!.Location}."
            ),
            PantryBatchStatus.LocationAdded => (
                "added",
                $"Added the location {PantryRules.CleanName(outcome.Entry!.Location)}."
            ),
            _ => ("refused", $"Refused: {DescribeRefusal(outcome)}"),
        };
        var looksLike =
            outcome.LooksLike is { } food && outcome.LooksLikeThere is null
                ? new PantryFoodRefOutput(food.Id, food.Name)
                : null;
        if (outcome.LooksLikeThere is { } there)
            message +=
                $" {outcome.Item!.Location} already lists {outcome.LooksLike!.Name} ({PantryReply.FormatDetails(PantryReply.BuildItem(there, outcome.LooksLike.Name))}, id {there.Id}); if they are the same thing, ask how much there is now, set that item to it, then remove this one.";
        else if (looksLike is not null)
            message +=
                $" The catalogue has {looksLike.Name} (foodId {looksLike.FoodId}); to link this item to it, set the item with that foodId.";
        return new PantryChangeResultOutput(
            position,
            FormatAction(outcome.Entry?.Action),
            result,
            message,
            item,
            outcome.Item?.Location,
            looksLike
        );
    }

    private static string DescribeRefusal(PantryBatchOutcome outcome)
    {
        var entry = outcome.Entry;
        var action = FormatAction(entry?.Action);
        return outcome.Refusal!.Value switch
        {
            PantryBatchRefusal.EntryMissing => "there was no entry.",
            PantryBatchRefusal.ActionUnknown =>
                "the action must be add, set, remove or add_location.",
            PantryBatchRefusal.FieldNotTaken => $"{action} does not take {outcome.Field}.",
            PantryBatchRefusal.NameOrFoodNeeded => "add takes a name or a foodId, and not both.",
            PantryBatchRefusal.NameInvalid =>
                $"a name is 1 to {PantryRules.ItemNameMaxLength} characters with a letter or digit.",
            PantryBatchRefusal.FoodUnknown =>
                $"\"{entry!.FoodId}\" is not a food of the catalogue; "
                    + (
                        entry.Action == PantryBatchAction.Set
                            ? "use a foodId that get_pantry or an answer gave."
                            : "add the item by its name."
                    ),
            PantryBatchRefusal.IdInvalid => entry!.Id is null
                ? $"{action} needs the item's id from get_pantry."
                : $"\"{entry.Id}\" is not an item id; use an id from get_pantry.",
            PantryBatchRefusal.NoSuchItem => $"the pantry has no item with id {entry!.Id}.",
            PantryBatchRefusal.NothingToSet =>
                "set needs at least one of state, amount, useBy, location or foodId.",
            PantryBatchRefusal.StateUnknown =>
                $"\"{entry!.State}\" is not a state: have, low or out.",
            PantryBatchRefusal.AmountInvalid =>
                $"\"{entry!.Amount}\" is not an amount that can be kept: a number above 0 of at most 9 digits, with or without a unit, such as 6, 500 g or 1 1/2 lb.",
            PantryBatchRefusal.UseByInvalid =>
                $"useBy is a date written yyyy-MM-dd from {PantryRules.UseByFirst.Year} to {PantryRules.UseByLast.Year}, and an item that is out has none.",
            PantryBatchRefusal.LocationNeeded => outcome.Locations is { Count: > 0 } named
                ? $"name a location: {string.Join(", ", named)}."
                : "the pantry has no location; if the person wants one, make it with add_location.",
            PantryBatchRefusal.NoSuchLocation => outcome.Locations is { Count: > 0 } there
                ? $"the pantry has no location \"{entry!.Location}\"; it has {string.Join(", ", there)}."
                : $"the pantry has no location \"{entry!.Location}\", and none yet.",
            PantryBatchRefusal.LocationNameMissing => "add_location needs a location name.",
            PantryBatchRefusal.LocationNameTooLong =>
                $"a location name is at most {PantryRules.NameMaxLength} characters.",
            PantryBatchRefusal.LocationNameTaken =>
                $"the pantry already has the location \"{PantryRules.CleanName(entry!.Location)}\".",
            PantryBatchRefusal.AlreadyThere => "that location already has that food.",
            PantryBatchRefusal.AmountThere =>
                $"{outcome.Item!.Name} in {outcome.Item.Location} already had {PantryAmounts.WriteAmount(outcome.Item.Stock.Amount!)}, and amounts are not added up. "
                    + $"Find out how much there is now and set it (id {outcome.Item.Stock.Id}).",
            _ => "only an own item can be given a foodId.",
        };
    }

    private static string? FormatAction(PantryBatchAction? action) =>
        action switch
        {
            PantryBatchAction.Add => "add",
            PantryBatchAction.Set => "set",
            PantryBatchAction.Remove => "remove",
            PantryBatchAction.AddLocation => "add_location",
            _ => null,
        };

    private static string FormatText(PantryUpdateOutput update)
    {
        var text = new StringBuilder();
        if (update.NeedsConfirmation)
        {
            text.AppendLine(
                "Nothing was changed: this call removes items, and removing needs confirmation."
            );
            text.AppendLine("It would remove:");
            foreach (var item in update.WouldRemove)
                text.AppendLine($"  {item.Name} from {item.Location} [id {item.Id}]");
            if (update.Results.Count > 0)
                text.AppendLine("These entries would be refused:");
        }
        foreach (var result in update.Results)
            text.AppendLine($"{result.Position}. {result.Action ?? "entry"}: {result.Message}");
        if (update.NeedsConfirmation)
            text.AppendLine(
                "Ask the person whether to remove these. If they agree, send the same call again with confirm true; every other entry is then applied too."
            );
        else
        {
            if (!update.Changed)
                text.AppendLine("Nothing in the pantry changed.");
            text.AppendLine(
                update.Locations.Count == 0
                    ? "The pantry has no locations."
                    : $"Locations: {string.Join(", ", update.Locations)}."
            );
        }
        return text.ToString().TrimEnd();
    }
}
