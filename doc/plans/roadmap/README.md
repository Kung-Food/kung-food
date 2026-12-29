# Roadmap items

One file per item of the [roadmap](../08-roadmap.md), named `<phase>-<item>-<name>.md`. This is the only home of what is built and what is not.

## Writing one

1. The file has a `## Built` list, a `## Not built` list, or both. What works but nobody has tried, or the owner skipped, goes under `## Not checked`.
2. One fact per line, at most 300 characters, with its ADR, or its issue when it has no ADR. Name the thing the line is about: a search hit shows the line alone, so do not start one with "It" or "Its".
3. Put a new fact beside the facts it belongs with, not at the end of the list: two branches that both add at the end conflict.
4. When something on the "Not built" list is built, remove its line and add one under "Built".
5. Say what it does, not how the choice was made; the ADR has that.
6. The line in the index changes only when the state does: when "Built" or "Not built" gets its first line or loses its last. `RoadmapRules` in `tests/KungFood.Architecture.Tests` fails when the state is wrong, when a line is too long, and when a list is not written this way.

A new item is a new file and a line at the end of its phase in the index. [0-checks-and-decisions.md](0-checks-and-decisions.md) is not an item: it holds what Phase 0 checked, skipped and left to decide.

## Tracking

- Project: https://github.com/orgs/Kung-Food/projects/1, with a `Phase` field to group by.
- One epic issue for each item planned at the start (issues 1 to 35), labelled `epic` plus a module label, in a milestone per phase.
- Phase 0 has one epic that is not an item: the technical checks from ADRs 0001 and 0002 and the Aspire testing check (issue 2).
- The Google Drive and Paprika importers are separate epics from the main import pipeline.
- Before work starts on an epic, split it into slice issues small enough for one pull request. Each slice carries its Given/When/Then scenarios from the plan as acceptance criteria.
- Phase 0 is split: issues 36 to 69, labelled `slice`, each a sub-issue of its epic with its dependencies listed.
