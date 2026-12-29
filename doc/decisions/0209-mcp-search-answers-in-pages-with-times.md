# 0209: MCP search_recipes answers in pages, with a total and each recipe's time

Date: 2026-12-27. Area: MCP, recipes. Status: accepted.

## Context

Issue 631, part of epic 21. `search_recipes` ([ADR 0061](0061-mcp-server-with-access-tokens.md)) answered at most 50 recipes and how many it answered. In a larger library an assistant could reach only the first 50 by title, or the first 50 of a tag, and nothing said that there were more. It also had to read each recipe to learn how long it takes, so it could not choose for a short evening from a list.

## Decision

1. **`offset`** says how many recipes to pass over: a whole number, 0 or more, 0 when left out. A negative one is a tool error and reads nothing. `limit` stays 1 to 50, 10 by default.
2. **The answer** keeps `count`, the recipes in this answer, and gains `total`, the recipes found, and `nextOffset`, what to send for the next page, null on the last. An offset past the end answers no recipes with the `total`, not an error. The text form numbers recipes by their place in the whole list and says which `offset` reads on.
3. **`minutes`** on each recipe is the time the recipe list shows, `RecipeListing.ShownMinutes` ([ADR 0085](0085-side-bar-leads-to-cookbooks-and-tags.md)): the total, or prep plus cook when both are given, else null.
4. **The tool cuts the page** from the answer of the existing `ListRecipes`, which already reads the whole list for the web app. The query does not change.

## Costs accepted

1. Each page reads the whole list again. A page is one request a person is waiting for, and the web app reads the same list each time it opens.
2. A recipe added or removed between two pages can make one recipe come twice or not at all.
3. A search with words keeps its best 200 matches ([ADR 0205](0205-the-recipe-list-is-sorted-on-the-device-except-a-search.md)), so its `total` is never more. The tool's description says so.

## Not chosen

1. **A larger limit.** One long answer fills an assistant's context whether it needs all of it or not, and any limit is passed by some library.
2. **A cursor.** It would keep pages steady while recipes change, for a list one household edits by hand.
3. **A time filter.** With `minutes` in the list an assistant can choose, and most of its value depends on recipes having a time.
