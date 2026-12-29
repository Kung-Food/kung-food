# 0221: A slice has a handler class for each of its jobs

Date: 2026-12-29. Area: layout. Status: accepted. Replaces decision 5 of [ADR 0004](0004-ports-and-adapters-layout.md).

## Context

Issue 656. ADR 0004 asked for one handler class per slice, so that the use cases sharing a slice's ports stay in one file. The slices grew: `PlanningHandlers` reached 1,731 lines and 15 messages, `ImportsHandlers` 1,558 and 15, `RecipesHandlers` 987 and 16, `PantryHandlers` 783 and 23. Each held several jobs whose private helpers hardly overlap: in Planning, three of 21 helpers served more than one job. A change to one job meant reading and editing the file of all of them.

The rule against calling another slice's handler was written down and not tested, and it was broken twice: `RecipePhotosHandlers` called `ImportsHandlers`, and the archive restore called `RecipePhotosHandlers`.

## Decision

1. **A slice may have several `[WolverineHandler]` classes, one for each job**, named for the job: `<Area>Handlers`. A slice with one job keeps one class. There is no limit on lines; a second job is the reason to split.
2. **A message has one handler.** With several classes in a slice, a second `Handle` for the same message would compile, so an architecture test fails it.
3. **No code in `src` calls a handler class by name**, in the same slice or another. A test may. What two handler classes share is in an internal helper class of the slice it belongs to: `WeekPlanReading`, `ImportSnapshotReading`, `ImportPictureReading`, `RecipeWriting`, `RecipePhotoStoring`. An architecture test names the file and the class.
4. **A `Configure(HandlerChain)` stays in the class that handles its message**, since Wolverine applies it to the chains of that class only.

## Costs accepted

1. The handler of a message is no longer in a file named for its slice. Search for the message's name.
2. Older decisions name `PlanningHandlers`, `ImportsHandlers` and `RecipesHandlers`. They stay as they were written.

## Not chosen

1. **One class per message.** ADR 0004 turned it down because it scatters a slice over many files, and that still holds.
2. **Partial classes of one `<Slice>Handlers`.** The file would be smaller but the class would not: every private helper would still be in reach of every job.
