# Archives

Bringing a Download everything zip back in as a background restore. Decision: [ADR 0043](../../../doc/decisions/0043-bringing-an-archive-back-in.md). The zip is written by [Export](../Export/README.md); change the two together.

## Rules

1. `StartArchiveRestore` runs only cheap guards (size, entry count, declared sizes, entry names, a manifest), keeps the upload in the blob store, records a queued restore in `IArchiveRestoreRepository` (`ArchiveRestores`, household-scoped) and emits `RunArchiveRestore`.
2. `ArchiveRestorer` first reads every entry once, counting real bytes (size, total and compression-ratio guards). A failure there adds nothing.
3. Each recipe is rebuilt from its `kungFood` object with `RecipeBuilder` (Recipes) under new ids: version 1, no kept versions. One whose title and content the household already has is skipped.
4. A photo is handed to the `AddRecipePhoto` handler, so the existing pipeline makes the sizes. Cookbooks are made or filled by name; one made takes the archive's colour and chosen cover (an unknown or missing colour is picked as for a new one), one already there keeps its own.
5. For a recipe it adds, `CookLogRestorer` adds the entries of `cooklog/<same name>.json` ([ADR 0069](../../../doc/decisions/0069-cook-log-in-the-archive.md)). A verdict is kept only for an eater whose name has the same `TextKey`; restore never creates an eater.
6. Progress is recorded as it goes and the restore ends with a summary that is kept. The upload is deleted when the work ends.
7. The restore has `ArchiveRules.RestoreBudget`; past it the restore is failed, and what was added stays. A restore found `Running` was stopped: before it reads the upload it sends again the sizes of photos still `Processing` (a settled one sent again does only that), it gives the one recipe in flight the photo and cook log entries it lacks, only when that recipe was made since the restore started and is not the same as one earlier in the archive, and it never lowers the progress ([ADR 0663](../../../doc/decisions/0663-time-budgets-for-background-jobs.md)). A new step for a recipe must be safe to run again there, and nothing after the restore is marked may throw.

## Where things are

`ArchiveRestoresController` serves `POST`, `GET` and a list under `/api/households/{h}/archive-restores`. Web app: `features/export/BringInArchive.vue` in **Your data** on `/account`, which finds the latest restore on return and reads it until it settles.
