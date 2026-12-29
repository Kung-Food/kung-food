# 0218: The browser remembers the recipe list's order

Date: 2026-12-27. Area: recipes, web app. Status: accepted. Built by issue 645.

## Context

The list's order was only in the address, so opening Recipes again went back to Name A–Z. [ADR 0205](0205-the-recipe-list-is-sorted-on-the-device-except-a-search.md) accepted that; in use it meant setting the order on every visit.

## Decision

1. **The browser keeps the order last chosen** from the Sort button, in the list or in a search. Choosing Name A–Z, the default, forgets it, and so does taking the order's chip off the list on a phone.
2. **The list uses it when it has no search and no order in the address**, and leaves the address alone.
3. **An order in the address wins** and is not remembered: following a link is not choosing.
4. **A search with no order in its address is by best match**, whatever is remembered, since the closest match is what a search is for. Choosing Best match, or taking the chip off in a search, leaves the remembered order alone, which returns when the search is cleared.

## Costs accepted

1. Each browser has its own order, shared by everyone who signs in there.
2. An order just chosen is in the address, so a search typed next keeps it ([ADR 0205](0205-the-recipe-list-is-sorted-on-the-device-except-a-search.md)); on a later visit the same search is by best match.
3. A copied address does not carry the remembered order.
4. With Fewest to buy or Use soon remembered, a visit when the pantry cannot answer lists by name and says why.

## Not chosen

1. Keeping it on the account: it needs an endpoint and a table for a small convenience.
2. Writing the remembered order into the address when the list opens: pressing Recipes while on the list then adds the same address to the history again, and Back seems to do nothing.
