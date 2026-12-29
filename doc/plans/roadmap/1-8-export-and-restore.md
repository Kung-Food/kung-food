# Export and restore

Phase 1, item 8. [Epic 17](https://github.com/Kung-Food/kung-food/issues/17). JSON-LD and full archive.

## Built

- A recipe downloads from the web app as schema.org JSON-LD with its source link ([ADR 0042](../../decisions/0042-export.md), issue 188).
- The household downloads from the web app as a streamed zip: recipes, every kept version, photos, cookbooks in order, README and manifest ([ADR 0042](../../decisions/0042-export.md)).
- An archive is brought back in from `/account` as a background restore ([ADR 0043](../../decisions/0043-bringing-an-archive-back-in.md), issue 190).
- A restore adds the recipes, photos and cookbooks the household lacks, with new ids and no kept versions ([ADR 0043](../../decisions/0043-bringing-an-archive-back-in.md)).
- Each cooked recipe's cook log is in the archive and restored with it ([ADR 0069](../../decisions/0069-cook-log-in-the-archive.md), issue 291).

## Not built

- Saved import pages and account data in the archive.
- Kept versions on restore.
- Archives from other apps.
- Cooklang.
- A scheduled or emailed export.
