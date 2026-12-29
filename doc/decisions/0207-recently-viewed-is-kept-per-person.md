# 0207: Recently viewed is kept per person, on the account

Date: 2026-12-26. Area: recipes, web app, data. Status: accepted. Built by issue 622.

## Context

Nothing recorded which recipe was opened, so the one just looked at had to be searched for again, often on another device. The list is sorted on the device ([ADR 0205](0205-the-recipe-list-is-sorted-on-the-device-except-a-search.md)).

## Decision

1. **The server keeps the last view** of each recipe for each person of a household, so a recipe opened on a laptop leads the list on a phone. One row, replaced by the next view and never by an older one: there is no history.
2. **It is private to the person.** Only their own recipe list and search carry `lastViewedAt`; no cookbook's list, export or assistant's answer does.
3. **The row is tied to the membership**, so it goes with it: today when the account or the household is deleted, as the app has no way to leave a household yet. It goes with the recipe too.
4. **A view is opening one of the household's own recipes**, on the recipe page or in cook mode, with a connection. Cards, search results, the editor, history, shared and public recipes and an assistant's reading do not count.
5. **Recently viewed is one more order**, `sort=viewed`, run on the device: never viewed last.

## Costs accepted

1. Opening a recipe writes once.
2. A view made offline is lost.
3. The list reads one more table.
4. In a search it sorts the best 200 matches only, like the other orders run on the device.
5. A list read by the server before the view was stored shows the recipe in its old place until the next read.

## Not chosen

1. A list kept on the device only: it would not follow the person to another device.
2. One list for the household: it would tell others what a person looks at.
3. A history of views: nothing asks for it.
