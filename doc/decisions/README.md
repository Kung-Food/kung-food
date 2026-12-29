# Decisions

One file per decision. This folder has no committed index, so branches that each add a decision do not conflict ([0655](0655-built-index-and-regenerated-files.md)).

## Find one

1. All titles at once: `grep -h "^# " doc/decisions/*.md`. The file names say nearly the same.
2. By area: `grep -lE "Area: [^.]*pantry" doc/decisions/*.md`.
3. The whole index, grouped by area, with each status: `./build.ps1 Generate-Decisions` writes `artifacts/decisions.md`.

## Add one

1. Name the file `NNNN-title.md`, where `NNNN` is the number of the issue it belongs to, in four digits. When that number is taken, by another decision of the issue or by an old record, add a letter: `0655b-title.md`. Records up to 0220 were numbered by counting and keep their numbers.
2. Start it with these three lines. The areas are separated by commas, the main one first; use one the index already has when it fits.

   ```
   # 0655: Title in about twelve words

   Date: 2026-12-29. Area: build, docs. Status: accepted.
   ```

3. When it replaces another decision, change only the status of the old one: `Status: superseded by [0655](0655-title.md).`, or `Status: accepted; its <part> is superseded by [0655](0655-title.md).`

The architecture tests fail when a record cannot be listed, two share a number, or one links on its status line to a record that does not exist.
