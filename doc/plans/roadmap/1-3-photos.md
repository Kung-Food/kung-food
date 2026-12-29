# Photos

Phase 1, item 3. [Epic 12](https://github.com/Kung-Food/kung-food/issues/12). Image pipeline and phone capture.

## Built

- A photo on a recipe, added from the phone or computer, replaced and removed ([ADR 0033](../../decisions/0033-recipe-photos.md), issue 169).
- A recipe photo is made into AVIF and WebP sizes with a blurhash placeholder in the background, and shown on the recipe and as a thumbnail in the list ([ADR 0033](../../decisions/0033-recipe-photos.md)).
- The editor sends a photo change only when the recipe is saved ([ADR 0036](../../decisions/0036-photo-saved-with-the-recipe.md), issue 175).
- The hero image of an imported page is copied at import and kept as the recipe's photo when the member agrees ([ADR 0034](../../decisions/0034-the-photo-of-an-imported-recipe.md), issue 142).
- On a phone a Take a photo button opens the rear camera ([ADR 0128](../../decisions/0128-crop-and-rotate-in-the-browser.md), issue 439).
- A held photo in the editor, or an image chosen on the import page, can be cropped and rotated in the browser on a canvas and sent as a JPEG, with no server change ([ADR 0128](../../decisions/0128-crop-and-rotate-in-the-browser.md)).
- The owner took a photo on a real iPhone on 2026-12-28, and it was upright and the right size on phone and desktop.

## Not built

- Cropping or rotating a photo already saved on a recipe.
- Aspect presets.
- Free rotation or straightening.
- A live camera view.
- Several photos.
- Step photos.
- Offline photos.
- A sweep of orphaned blobs.

## Not checked

- Trying the crop on a real iPhone is not recorded.
