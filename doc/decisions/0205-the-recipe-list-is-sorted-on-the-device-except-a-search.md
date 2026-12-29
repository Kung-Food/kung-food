# 0205: The recipe list is sorted on the device, except a search

Date: 2026-12-26. Area: recipes, web app. Status: accepted. Built by issue 621.

## Context

The recipe list was always by name, with two pantry orders in the Filters panel. Members want to sort it by date, by their cooking and by time. The device already holds the whole list and narrows it there ([ADR 0172](0172-the-recipe-list-shows-verdicts-and-filters-on-the-device.md)), but a search returns at most 200 matches ([ADR 0037](0037-recipe-search.md)).

## Decision

1. **Ten orders, from a Sort button beside Filters**, kept in the address as `sort`: Name A–Z (the default), Name Z–A, Newest added, Recently edited, Not cooked lately, Recently cooked, Best liked, Quickest, Fewest to buy and Use soon. A search also has Best match, its default.
2. **Orders run on the device**, because the whole list is already there and all but the two pantry orders work offline. The server would pay off only with paging, which would also have to move the filters, the counts and the pantry fit to the server.
3. **A search is the exception.** `sort` `name`, `name-desc`, `newest` or `edited` decides which 200 matches the server keeps, so "Newest added" never misses a newer match. The list item gains `updatedAt`, so that the device can sort by Recently edited.
4. **Best liked adds up the newest verdicts with the week planner's points** (loved 3, liked 2, tolerated 0, refused -8).
5. **The order is not a filter.** Clearing the filters or the search keeps it, so Name A–Z chosen in one search is also the order of the next.

## Costs accepted

1. The other six orders of a search sort the best 200 matches only.
2. A search asks the server again when its order becomes, or stops being, one of the four.
3. The order is not remembered between visits.
4. Renaming a tag saves every recipe that has it ([ADR 0072](0072-renaming-and-merging-tags.md)), so they all go to the top of Recently edited once the list is read again.

Added later: see [ADR 0207](0207-recently-viewed-is-kept-per-person.md): an eleventh order, Recently viewed, after Recently edited, run on the device.

Added later: see [ADR 0218](0218-the-browser-remembers-the-recipe-lists-order.md): the browser remembers the order between visits.
