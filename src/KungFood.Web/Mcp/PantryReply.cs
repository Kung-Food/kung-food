using System.Text;
using KungFood.Domain.Pantry;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class PantryReply
{
    public static CallToolResult From(IReadOnlyList<PantryLocationView> locations)
    {
        var output = new PantryOutput([
            .. locations.Select(l => new PantryLocationOutput(
                l.Name,
                [.. l.Stock.Select(s => BuildItem(s.Stock, s.Name))]
            )),
        ]);
        return McpReply.Success(FormatText(output), output);
    }

    public static PantryItemOutput BuildItem(PantryStock stock, string name) =>
        new(
            stock.Id,
            name,
            stock.FoodId,
            FormatState(stock.State),
            stock.Amount is null ? null : PantryAmounts.WriteAmount(stock.Amount),
            stock.UseBy?.ToString("yyyy-MM-dd")
        );

    public static string FormatDetails(PantryItemOutput item) =>
        item.State
        + (item.Amount is null ? "" : $", {item.Amount}")
        + (item.UseBy is null ? "" : $", use by {item.UseBy}");

    private static string FormatState(StockState state) =>
        state switch
        {
            StockState.Have => "have",
            StockState.Low => "low",
            _ => "out",
        };

    private static string FormatText(PantryOutput pantry)
    {
        if (pantry.Locations.Count == 0)
            return "The pantry has no locations.";

        var text = new StringBuilder();
        foreach (var location in pantry.Locations)
        {
            text.AppendLine(location.Name);
            if (location.Items.Count == 0)
                text.AppendLine("  nothing");
            foreach (var item in location.Items)
            {
                var kind = item.FoodId is null ? "own item" : $"foodId {item.FoodId}";
                text.AppendLine($"  {item.Name}: {FormatDetails(item)} [id {item.Id}, {kind}]");
            }
        }
        return text.ToString().TrimEnd();
    }
}
