# Merge conflicts in generated files

Never merge a generated file by hand. Take `main`'s, then generate it again from what the merged branch says. This page is for merging `origin/main` into your branch, where `--theirs` is `main`.

Resolve the conflicts in hand-written code first: the generators read it.

## The API: `src/web/openapi.json` and `src/web/src/api/generated/`

If git says `generated/index.ts` was deleted on `main`, run `git rm src/web/src/api/generated/index.ts` first: the client no longer has that file.

```
git checkout --theirs -- src/web/openapi.json src/web/src/api/generated
./build.ps1 Test-Web --update-golden   # fails once on purpose
./build.ps1 Generate-Api
git add src/web/openapi.json src/web/src/api/generated
```

Run the last three also when both sides changed the API and git reported no conflict. `Test-Web` and `check:api` fail on a stale file.

## The EF Core model snapshot: `KungFoodDbContextModelSnapshot.cs`

The snapshot must describe `main`'s migrations followed by yours, so yours is made again on top.

1. Take `main`'s snapshot:

   ```
   git checkout --theirs -- src/DataSources/KungFood.DataSources.Postgres/Migrations/KungFoodDbContextModelSnapshot.cs
   ```

2. List your migrations, and keep a copy of any SQL you wrote in them by hand:

   ```
   git diff --name-only --diff-filter=A origin/main...HEAD -- src/DataSources/KungFood.DataSources.Postgres/Migrations
   ```

3. Delete those files, each `.cs` with its `.Designer.cs`. Only yours, never one that is on `main`.
4. Add the migration again under its old name. Several migrations become one, under the last one's name. It gets a new timestamp, after `main`'s:

   ```
   dotnet ef migrations add <Name> --project src/DataSources/KungFood.DataSources.Postgres --startup-project src/KungFood.Migrator --output-dir Migrations
   ```

5. Put your own SQL back, and read the migration: it holds your change and nothing of `main`'s.
6. `git add` the folder.

A development database that already ran the old migration has to be made again.

## Other generated files

Take `main`'s, run the target, add the file.

| File | Target |
|---|---|
| `doc/problems.md` | `Generate-Problems` |
| `doc/site/docs/configuration/reference.md` | `Generate-Config` |
| `src/KungFood.Domain/Data/food-weights.json`, `food-nutrients.json` | `Generate-FoodData` |
| `src/web/package-lock.json`, `doc/site/package-lock.json` | none: merge `package.json` by hand, then `npm install` in that folder |

## The decision index

The index is not committed any more ([ADR 0655](decisions/0655-built-index-and-regenerated-files.md)). For a branch that added or changed rows in `doc/decisions/README.md`:

1. Before taking `main`'s file, list your rows: `git diff origin/main...HEAD -- doc/decisions/README.md`.
2. Put the area and status of each into the third line of its ADR. An old ADR that yours partly replaces often has that only in its row, and no test notices when it is lost.
3. Name your ADR by its issue's number ([how](decisions/README.md#add-one)).
4. Take `main`'s file: `git checkout --theirs -- doc/decisions/README.md`.
