# 0219: A member chooses the start page

Date: 2026-12-28. Area: accounts, web app. Status: accepted. Built by issue 649.

## Context

The app opened on Tonight ([ADR 0174](0174-tonight-is-the-first-page.md)). Not every member wants to land there every time.

## Decision

1. **A member chooses Tonight, Recipes or Shopping** in a Start page row on the account page. Until then it is Tonight.
2. **It is saved on the account**, not the device: chosen once, it holds everywhere. The device keeps a copy only to open the right page offline, and forgets it on signing out.
3. **It applies every time the app is opened**, not only after signing in, because people stay signed in. A link to a page leads to that page.
4. **`/` is the start page and Tonight moved to `/tonight`**, so a reload on Tonight stays there.
5. **The navigation order does not change.**

## Costs accepted

1. A bookmark of `/` saved for Tonight follows the choice.

## Not chosen

1. A choice per device, or an override per device: it is one more thing to set on each.
2. Other pages (Plan, Pantry, Cookbooks, Menus): these three are where a visit starts.
