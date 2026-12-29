# 0658: One file per roadmap item

Date: 2026-12-29. Area: docs, build. Status: accepted.

## Context

Issue 658. The roadmap was one file of about 22,000 tokens. Each item was one paragraph that every feature added a sentence to, up to 8,146 characters long. Two costs followed:

- Reading: one search hit returned a whole paragraph, and a session that needed one item paid for all of them.
- Merging: work runs in parallel branches, and Git merges by line. Two branches that touched the same item always conflicted. The roadmap was in 27 of the 100 conflicted merges in the repository's history up to 2026-12-29.

## Decision

- [08-roadmap.md](../plans/08-roadmap.md) keeps its path and becomes an index: the phases, and one line per item with a link and a state.
- Each item has one file in [doc/plans/roadmap/](../plans/roadmap/README.md), with a "Built" list, a "Not built" list and, for what is untried or was skipped, a "Not checked" list. One fact per line, at most 300 characters. The folder's README has the rules for writing one.
- The state is one of three words and follows from the lists: only "Built" is *Built*, only "Not built" is *Not built*, both is *Partly built*. So it changes only when a list gets its first line or loses its last, and a normal feature edits only its item's file.
- `RoadmapRules` in the architecture tests fails when a line is too long, when an item is missing from the index or under the wrong number, when a state does not match the lists, and when a list is written so that the test could not read it. CI runs it on a pull request that touches `doc/plans/`.

## Considered

- **No state in the index.** No conflicts at all, but the question the roadmap is opened for most, what is built, would need every file.
- **An index generated from the files.** A generated file is one more thing to regenerate and to conflict on; the test gives the same guarantee for a line that hardly ever changes.
- **A state in words** ("built, except offline"). It would change with every feature and bring the conflicts back.
- **`merge=union` for the item files.** Git would then keep both sides without asking, also when two branches changed the same line or one of them removed it, so a "not built" line could come back unseen.

## Consequences

- Most items read *Partly built*, some of them only for a small leftover. How much is left is in the item's file.
- Some conflicts remain, over single lines: two branches that add at the same place of one item or remove neighbouring lines, two new items in one phase, and two state changes on neighbouring index lines. New facts go beside the facts they belong with, not at the end.
- ADRs that say "Phase 2 item 4 of the roadmap" still lead to the index, where the numbers are unchanged.
