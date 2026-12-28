# 0218: The browser remembers the recipe list's order

Date: 2026-12-27. Status: accepted. Built by issue 645.

## Context

The list's order was only in the address, so opening Recipes again went back to Name A–Z. [ADR 0205](0205-the-recipe-list-is-sorted-on-the-device-except-a-search.md) accepted that; in use it meant setting the order on every visit.

## Decision

1. **The browser keeps the order last chosen** from the Sort button. Name A–Z, the default, keeps nothing.
2. **The list puts it in the address** when it opens with no search and no order, replacing the history entry. The address stays the one place the page reads its order from.
3. **An order in the address wins** and is not remembered: following a link is not choosing.
4. **Best match belongs to one search.** Choosing it leaves the remembered order alone, which returns when the search is cleared.

## Costs accepted

1. Each browser has its own order, shared by everyone who signs in there.
2. With Fewest to buy or Use soon remembered, a visit when the pantry cannot answer opens by name and says why.

## Not chosen

1. Keeping it on the account: it needs an endpoint and a table for a small convenience.
2. Reading the remembered order without writing it to the address: the page would then have two sources for its order, and Best match in a search would need a value of its own.
