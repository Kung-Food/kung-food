# Shopping list

Phase 2, item 3. [Epic 20](https://github.com/Kung-Food/kung-food/issues/20). Merge, aisles, real-time household sync, offline.

## Built

- One list per household, filled from a recipe and by hand ([ADR 0048](../../decisions/0048-shopping-list.md), issue 200).
- Items are merged by catalogue food with each contribution kept, as exact amounts or one estimated total in grams ([ADR 0048](../../decisions/0048-shopping-list.md)).
- Check off, remove a recipe's share, clear checked, grouped by aisle ([ADR 0048](../../decisions/0048-shopping-list.md)).
- A list built from a planned week by hand ([ADR 0052](../../decisions/0052-shopping-list-from-a-week.md), issue 209).
- Checked catalogue foods can be put in the pantry from the list ([ADR 0081](../../decisions/0081-checked-items-to-the-pantry.md), issue 330).
- Real-time household sync: a notice and a re-read over SignalR, with a version on the list ([ADR 0049](../../decisions/0049-live-shopping-list.md), issue 202).
- The list works offline and is kept on the device ([ADR 0050](../../decisions/0050-offline-shopping-list.md), issue 205).
- Ticks, changed amounts, hand-added items and deletes made offline are queued and sent in order when the connection returns; an added item sent twice is added once ([ADR 0050](../../decisions/0050-offline-shopping-list.md)).
- Sign-out clears the kept list and the queue ([ADR 0050](../../decisions/0050-offline-shopping-list.md)).
- Adding a recipe, removing its share, putting away and emptying the cart stay online only ([ADR 0050](../../decisions/0050-offline-shopping-list.md)).

## Not built

- Stores and per-store aisle order.
- Field patches with per-field timestamps.
- Background sync when the app is closed.
- The general change feed.
- Taking the pantry's amounts off: a week's list leaves out a food on hand whole, see [pantry fit](3-2-pantry-fit.md).
- Staples.
- Connectors.
- Dragging.
- Presence.
- Keeping the list in step when a plan changes.
