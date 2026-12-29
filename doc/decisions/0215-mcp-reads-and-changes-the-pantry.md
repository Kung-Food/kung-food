# 0215: MCP tools read and change the pantry, with changes behind their own permission

Date: 2026-12-27. Area: MCP, pantry, accounts. Status: accepted.

## Context

Issue 639, part of epic 21. An assistant saw the pantry only as a list of foods on hand (`get_planning_context`) and could not change it. "We are out of milk" or "I bought these ten things" meant opening the app, which already has the rules ([ADR 0079](0079-pantry-by-hand.md), [ADR 0167](0167-own-items-in-the-pantry.md)).

## Decision

1. **`get_pantry`, for every token.** The whole pantry: locations in the household's order, items by name, each with its id, `foodId` (none for an own item), state, amount and use-by day. A `location` name, case ignored, gives that one only.
2. **`update_pantry`, one command, 1 to 100 entries** applied in order as one update, one version and one notice. An entry is `add`, `set`, `remove` or `add_location`. Locations are named, not numbered. The pure rule is `PantryBatch` (domain), built on `PantryRules`.
3. **Each entry is all or nothing, and a refused one does not stop the others**, as for the shopping list ([ADR 0062](0062-mcp-shopping-list-changes.md)). A field the action does not take, or that no action has, is refused, never ignored. An empty value is as if left out, in every field: it says nothing and clears nothing. `set` clears an amount or a use-by day only when told "none". A JSON number in a text field is read as its digits. A `set` that links and moves is one change, judged on the location the item goes to.
4. **A name that is exactly a catalogue name is that food; any other is an own item** (0167). When the matcher reads a food in the words, the answer offers it, and `set` with its `foodId` links it; when the location already has that food, the answer shows that item, and says to ask how much there is now before one of the two is removed. Nothing is guessed.
5. **Without a location, `add` takes the one location that has the item, else the only location.** Otherwise it is refused and the locations are named.
6. **Amounts are never added up.** An `add` that states another amount for an item that has one and is not out is refused. An amount is read from text ("1 1/2 lb") and kept exactly, and written so that it reads back the same.
7. **A new permission, `ChangePantry` (32), OAuth scope `pantry:write`.** No other permission covers the pantry, and no token made before gains it.
8. **Removing needs `confirm: true`.** Without it nothing changes, the other entries included, and the answer names what would go and every entry that would be refused.

"AI proposes, people approve" is met as in [0062](0062-mcp-shopping-list-changes.md): by the permission the member gave and the confirmation their client asks. Hints of `update_pantry`: not read-only, destructive, not idempotent, not open-world.

## Costs accepted

1. `confirm` is a convention the model follows, not a check that a person agreed.
2. A change without a removal needs no confirmation and keeps no earlier version of the pantry.
3. The assistant can still give an amount it worked out; the description asks it not to.
4. An item that was out and still has an amount keeps it when it is added again without one, as in the app. The answer shows the amount.
5. Any other wrong JSON type in a field (true, a list, an object) fails the whole call with the MCP library's general error, and no entry is applied.

## Not chosen

1. **Single tools per change.** Ten bought things would be ten calls and ten notices.
2. **Location ids.** Names are unique in a household, and a person says the name.
3. **Adding amounts together.** It needs unit conversion and a guess that nothing was used.
4. **Renaming, reordering and removing locations.** Removing takes the stock with it; the app asks first.
