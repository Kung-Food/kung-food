# 0655: The decision index is built, and generated files are made again instead of merged

Date: 2026-12-29. Area: build, docs. Status: accepted.

## Context

Several sessions build slices at the same time, each in its own worktree and pull request. Replaying all 449 merge commits with `git merge-tree` gave 100 conflicts, and 81 of them were only in Markdown or generated files: `doc/decisions/README.md` in 64, `generated/index.ts` and `08-roadmap.md` in 27 each, `generated/sdk.gen.ts` in 18, the EF model snapshot in 14. Most were two branches adding to the same end of a list, or to the same long line. The roadmap is split in [ADR 0658](0658-one-file-per-roadmap-item.md).

## Decision

1. **The decision index is built, not committed.** Each ADR's third line has its date, area and status. `./build.ps1 Generate-Decisions` writes `artifacts/decisions.md` from them, and the architecture tests fail for a record it could not list.
2. **A new ADR has its issue's number.** Two branches never share an issue, so they never pick one number. When the number is taken, by another ADR of the issue or by an old record, it adds a letter. Records 0001 to 0221 keep their numbers. A test refuses 0222 to 0240, the numbers a branch that still counts would take; the issues with those numbers are closed.
3. **The generated client has no `index.ts`**, which nothing imported, and Prettier formats the rest, so an import list has one name per line.
4. **A generated file is never merged by hand.** [Merge conflicts](../merge-conflicts.md) says how to make each one again.

## Why

1. A committed index sorted by area or by title was measured on the 219 records: of the pairs with neighbouring numbers, 24% would have been inserted side by side when sorted by area and title, and 10% when sorted by title alone. Not committing it makes that zero, and no branch has to run a generator for it.
2. The file names already say what each record decides, so the folder listing on GitHub serves a reader who has not run the target.

## Costs accepted

1. The index with areas and statuses needs a command. `grep` on the headings needs none.
2. ADR numbers no longer run without gaps, and the new ones follow the order of issues, not of decisions.
3. Prettier is a development dependency of the web app, used only on the generated client. A Prettier upgrade can change the files, so its version is exact.
4. `sdk.gen.ts`, `types.gen.ts` and `openapi.json` can still conflict when two branches add neighbouring operations, and the EF snapshot when two branches change neighbouring entities.

## Not chosen

1. `merge=union` in `.gitattributes`: it keeps both sides of a table row without asking, and duplicates a line both sides changed.
2. A CI job that commits the index to `main`: it needs a token that may push there.
3. Numbering an ADR by its pull request: the number is not known while the ADR is written.
