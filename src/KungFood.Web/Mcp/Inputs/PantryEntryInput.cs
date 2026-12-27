using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KungFood.Web.Mcp.Inputs;

internal sealed record PantryEntryInput(
    [property: Description("add, set, remove or add_location.")] string? Action,
    [property: Description(
        "For add: the item's name, such as \"milk\" or \"chili crisp\". Give a name or a foodId."
    )]
        string? Name = null,
    [property: Description(
        "For add: a catalogue food id instead of a name. For set: the food an own item is, to link it."
    )]
        string? FoodId = null,
    [property: Description("For set and remove: the item's id, as get_pantry gives it.")]
        string? Id = null,
    [property: Description(
        "A location's name. For add: where to put it. For set: where to move it. For add_location: the new location."
    )]
        string? Location = null,
    [property: Description("For add and set: have, low or out.")] string? State = null,
    [property: Description(
        "For add and set: an amount the person stated, a number or a number and a unit, such as \"6\", \"500 g\" or \"1 1/2 lb\". For set, \"none\" clears it."
    )]
        string? Amount = null,
    [property: Description(
        "For add and set: the day to use it by, yyyy-MM-dd. For set, \"none\" clears it."
    )]
        string? UseBy = null
)
{
    /// <summary>What the entry states under names no action has.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? OtherFields { get; init; }
}
