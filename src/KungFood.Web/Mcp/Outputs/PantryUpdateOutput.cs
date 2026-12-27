namespace KungFood.Web.Mcp.Outputs;

/// <param name="Changed">False when nothing was changed.</param>
/// <param name="NeedsConfirmation">True when the call would remove items without confirm: nothing was changed, and calling again with confirm true applies it.</param>
/// <param name="Results">What happened to each entry, in order; only the refused ones when the call needs confirmation.</param>
/// <param name="WouldRemove">The items a call that needs confirmation would remove.</param>
/// <param name="Locations">The pantry's locations as it now stands.</param>
internal sealed record PantryUpdateOutput(
    bool Changed,
    bool NeedsConfirmation,
    IReadOnlyList<PantryChangeResultOutput> Results,
    IReadOnlyList<PantryRemovalOutput> WouldRemove,
    IReadOnlyList<string> Locations
);
