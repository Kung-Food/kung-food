# Import

Phase 1, item 2. [Epic 9](https://github.com/Kung-Food/kung-food/issues/9), [epic 10](https://github.com/Kung-Food/kung-food/issues/10) for Google Drive, [epic 11](https://github.com/Kung-Food/kung-food/issues/11) for Paprika.
URL, pasted text, photo, PDF, Word, Google Drive, Paprika, with a review screen, deleting a recipe and a batch queue.

## Built

- A URL and pasted text.
- A text PDF or Word `.docx` file with one recipe ([ADR 0030](../../decisions/0030-importing-an-uploaded-file.md)).
- A scanned PDF, a photo or a Word file of pictures, read by a vision model ([ADR 0031](../../decisions/0031-reading-scans-and-photos-with-a-model.md)).
- Several recipes in one file, found by code and chosen from a list, with a queue of unfinished imports ([ADR 0032](../../decisions/0032-several-recipes-in-one-document.md)).
- The page's own photo, copied privately and offered at review ([ADR 0034](../../decisions/0034-the-photo-of-an-imported-recipe.md)).
- A review screen beside the page, where the member corrects the lines the parser was unsure of and saves a recipe that records where it came from ([ADR 0024](../../decisions/0024-saving-an-import-with-provenance.md)).
- A model fills only the gaps code could not read and reads ingredient lines the parser doubted; the member confirms before saving ([ADR 0025](../../decisions/0025-model-fallback-for-imports.md)).
- On a poor draft the member can have a model read the ingredients and steps again ([ADR 0025](../../decisions/0025-model-fallback-for-imports.md)).
- A draft that looks like a recipe the household has says so ([ADR 0028](../../decisions/0028-duplicate-imports.md)).
- Deleting a recipe, an imported one too, removes its versions and the saved page and keeps the import as a record ([ADR 0029](../../decisions/0029-deleting-a-recipe.md)).
- The page that starts an import is one box, and the list of unfinished imports says what waits ([ADR 0181](../../decisions/0181-one-box-to-bring-in-a-recipe.md), issue 567).
- Paprika: a `.paprikarecipes` export read by code with no model, its recipes chosen from a list, with tags and photo ([ADR 0067](../../decisions/0067-paprika-export-file.md)).
- Paprika: a lone `.paprikarecipe` is read as a one-recipe export (addendum to [ADR 0067](../../decisions/0067-paprika-export-file.md)).
- Google Drive: a member picks up to 20 files in Google's Picker (`drive.file` only) and each becomes an import as if uploaded, a Doc read as `.docx` ([ADR 0125](../../decisions/0125-google-drive-import.md)).
- Google Drive: the recipe links back to the file ([ADR 0125](../../decisions/0125-google-drive-import.md)).
- Google Drive: the owner imported a folder of documents from real Google Drive on 2026-12-28.
- Model gateway: four providers, capability routing, a monthly cap per household ([ADR 0023](../../decisions/0023-model-gateway.md)).
- A household's model usage this month is on the account page ([ADR 0075](../../decisions/0075-model-usage-on-the-account-page.md)).
- YouTube: an address is read with yt-dlp when the program is on the server's PATH: title, channel, whole description, transcript and picture ([ADR 0164](../../decisions/0164-youtube-videos-are-read-with-yt-dlp.md)).
- YouTube: without yt-dlp, the video is read from its page's data, description only ([ADR 0164](../../decisions/0164-youtube-videos-are-read-with-yt-dlp.md)).
- The API image carries yt-dlp ([ADR 0200](../../decisions/0200-yt-dlp-in-the-api-image.md), issue 608).

## Not built

- Paprika's other exports, extra photos, a rating or Paprika's ingredient groups ([ADR 0067](../../decisions/0067-paprika-export-file.md)).
- Google Drive: a folder as one item ([ADR 0125](../../decisions/0125-google-drive-import.md)).
- Google Drive: re-importing a file when it changes ([ADR 0125](../../decisions/0125-google-drive-import.md)).
- Google Drive: Sheets and Slides ([ADR 0125](../../decisions/0125-google-drive-import.md)).
- YouTube: spoken ingredients are not reworded into lines, so a draft holds only what the text says word for word ([ADR 0164](../../decisions/0164-youtube-videos-are-read-with-yt-dlp.md)).
- RDFa and OpenGraph reading.
- A headless-browser fetch for JavaScript pages.
- A preview beside the draft.
- Splitting a scan or photo.

## Not checked

- Paprika: not run on a real export, only on files the tests build from the format as two open-source importers read it ([ADR 0067](../../decisions/0067-paprika-export-file.md)).
- YouTube: the tests of the reader use a stand-in for yt-dlp ([ADR 0200](../../decisions/0200-yt-dlp-in-the-api-image.md)).
