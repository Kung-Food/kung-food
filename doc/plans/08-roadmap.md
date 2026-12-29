# Roadmap

Written 2026-12-06. Every item is in one of three states:

- **Built**: nothing is left on its "Not built" list.
- **Partly built**: it works, and its file lists what is left.
- **Not built**.

Each item has one file in [roadmap/](roadmap/README.md), which says what is built, not built and not checked. A change edits that file; the line here changes only when the state does. Durations are relative sizes, guessed for one developer with coding agents.

## Phase 0: Foundations and proof (about 2 to 3 weeks)

Removes the two biggest risks before features are built. Exit: a signed-in user sees a hard-coded recipe that scales correctly, on phone and desktop. [Checks, skipped checks and open decisions](roadmap/0-checks-and-decisions.md).

1. [Solution skeleton](roadmap/0-1-solution-skeleton.md). Built.
2. [Accounts and households](roadmap/0-2-accounts-and-households.md). Partly built.
3. [Web app skeleton](roadmap/0-3-web-app-skeleton.md). Built.
4. [Kitchen engine v0](roadmap/0-4-kitchen-engine.md). Built.
5. [Design tokens](roadmap/0-5-design-tokens.md). Built.
6. [Project docs](roadmap/0-6-project-docs.md). Built.

## Phase 1: Get my recipes in (about 6 to 8 weeks)

Answers frustrations 1, 6, 9, 10, 11. Exit: your recipes from Drive, ReciMe and Skylight live in Kung Food and read better than where they came from.

1. [Recipes and the editor](roadmap/1-1-recipes-and-editor.md). Built.
2. [Import](roadmap/1-2-import.md). Partly built.
3. [Photos](roadmap/1-3-photos.md). Partly built.
4. [Scaling and units](roadmap/1-4-scaling-and-units.md). Partly built.
5. [Foods and weights](roadmap/1-5-foods-and-weights.md). Partly built.
6. [Cookbooks, tags and search](roadmap/1-6-cookbooks-tags-search.md). Partly built.
7. [Cook mode](roadmap/1-7-cook-mode.md). Partly built.
8. [Export and restore](roadmap/1-8-export-and-restore.md). Partly built.

## Phase 2: Plan and shop (about 5 to 6 weeks)

Answers frustrations 2, 3, 4 (in part). Exit: you plan a week in ten minutes, in the app or by talking to Claude, and shop from the list.

1. [Cook log](roadmap/2-1-cook-log.md). Partly built.
2. [Week planner](roadmap/2-2-week-planner.md). Partly built.
3. [Shopping list](roadmap/2-3-shopping-list.md). Partly built.
4. [MCP server](roadmap/2-4-mcp-server.md). Partly built.
5. [Calendar feed](roadmap/2-5-calendar-feed.md). Partly built.

## Phase 3: Use what I have (about 5 to 6 weeks)

Answers frustrations 5, 7, 8, 12, 13. Exit: the planner prefers what is in the house, and another household co-edits a cookbook with you.

1. [Pantry](roadmap/3-1-pantry.md). Partly built.
2. [Pantry fit](roadmap/3-2-pantry-fit.md). Partly built.
3. [Pantry-aware planning](roadmap/3-3-pantry-aware-planning.md). Partly built.
4. [Scaling by what you have](roadmap/3-4-scaling-by-what-you-have.md). Partly built.
5. [Shared cookbooks](roadmap/3-5-shared-cookbooks.md). Partly built.
6. [Cookbook organisation](roadmap/3-6-cookbook-organisation.md). Partly built.
7. [Sub-recipes](roadmap/3-7-sub-recipes.md). Partly built.

## Phase 4: Reach and polish (open-ended)

1. [Voice and connectors](roadmap/4-1-voice-and-connectors.md). Not built.
2. [Sending pages to import](roadmap/4-2-sending-pages-to-import.md). Partly built.
3. [Assistant widgets](roadmap/4-3-assistant-widgets.md). Not built.
4. [Other app importers](roadmap/4-4-other-app-importers.md). Not built.
5. [Suggestions on shared recipes](roadmap/4-5-suggestions-on-shared-recipes.md). Not built.
6. [Nutrition, printing and menus](roadmap/4-6-nutrition-printing-menus.md). Partly built.
7. [A denser, cleaner look](roadmap/4-7-denser-look.md). Partly built.
8. [Documentation site](roadmap/4-8-documentation-site.md). Partly built.
9. [Instance admin](roadmap/4-9-instance-admin.md). Partly built.
10. [Blob store choices](roadmap/4-10-blob-store-choices.md). Partly built.
11. [Design upgrade](roadmap/4-11-design-upgrade.md). Partly built.
12. [Helm chart](roadmap/4-12-helm-chart.md). Partly built.
13. [A household's own model key](roadmap/4-13-own-model-key.md). Built.
14. [Mobile app](roadmap/4-14-mobile-app.md). Not built.
