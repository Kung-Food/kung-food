# Pantry

Phase 3, item 1. [Epic 23](https://github.com/Kung-Food/kung-food/issues/23). Locations, fuzzy stock, photo, barcode and receipt capture.

## Built

- Locations a household names itself, 1 to 40 characters, unique ignoring case: add, rename, reorder, remove; removing takes the stock in it ([ADR 0079](../../decisions/0079-pantry-by-hand.md), issue 327).
- Catalogue foods stocked in a location as have, low or out: one food once per location, in several locations ([ADR 0079](../../decisions/0079-pantry-by-hand.md)).
- An optional exact amount per item ([ADR 0079](../../decisions/0079-pantry-by-hand.md)).
- A `/pantry` page with adding by food name, removing and live updates for the household, online only ([ADR 0079](../../decisions/0079-pantry-by-hand.md)).
- A ⋮ menu on each pantry item with have, low and out, sent at once with Undo; the row shows a tag only for low and out ([ADR 0654](../../decisions/0654-a-menu-on-each-pantry-item.md), issue 654).
- "Move to…" and "Copy to…" in an item's menu ask for the location; a copy keeps the state, the exact amount and the use-by date ([ADR 0654](../../decisions/0654-a-menu-on-each-pantry-item.md)).
- "Add to shopping list" in an item's menu, which says "On your shopping list" when it is there (issue 672).
- The add box with location chips, results that float over the pantry or fill a phone's screen, Restock for a food that is low or out, Enter and Undo for each add ([ADR 0165](../../decisions/0165-pantry-add-box.md), issue 530).
- From the shopping list: its checked catalogue foods are put in the pantry from a sheet next to "Clear checked", online only ([ADR 0081](../../decisions/0081-checked-items-to-the-pantry.md), issue 330).
- In the "put in the pantry" sheet each checked food of the list is ticked with a location: the one that already stocks it, else the last chosen, else the first ([ADR 0081](../../decisions/0081-checked-items-to-the-pantry.md)).
- The list's checked foods go in as have in one all-or-nothing change that leaves an exact amount and the list as they are ([ADR 0081](../../decisions/0081-checked-items-to-the-pantry.md)).
- "Add from a photo", offered when a model is configured and the budget is not spent: one to three photos go to a model, which names the foods it can clearly see ([ADR 0082](../../decisions/0082-pantry-from-a-photo.md), issue 333).
- "Add from a photo": code matches each food to one catalogue food, and the sheet lists them ticked with a location: where already stocked, else the one chosen ([ADR 0082](../../decisions/0082-pantry-from-a-photo.md)).
- What matched nothing is listed unticked, in the model's words, to put in as an own item ([ADR 0082](../../decisions/0082-pantry-from-a-photo.md)).
- Nothing from a photo is saved until the member confirms, and the photos are never kept ([ADR 0082](../../decisions/0082-pantry-from-a-photo.md)).
- "Add from a photo" was tried on nine real photos, after one round of fixes: it offered 19 of 31 clear foods rightly, and 4 of its 27 offers were not right; the ADR has the causes ([ADR 0082](../../decisions/0082-pantry-from-a-photo.md)).
- A use-by date on a stock that is have or low, set or cleared in the item's panel, with the row saying when it is near or past ([ADR 0091](../../decisions/0091-use-by-dates.md), issue 356).
- Marking a stock out clears its use-by date, moving it keeps it ([ADR 0091](../../decisions/0091-use-by-dates.md)).
- After a new "I cooked this" is saved (recipe page, cook mode, `/plan`), a "What is left?" step follows, in the same panel or on cook mode's own screen, online only ([ADR 0104](../../decisions/0104-what-is-left-after-cooking.md), issue 385).
- In "What is left?" each catalogue food of the recipe that is have or low gets a row, from the stock with the earliest use-by date ([ADR 0104](../../decisions/0104-what-is-left-after-cooking.md)).
- "What is left?" proposes a stock with an exact amount with the recipe's lines at the cooked scale taken off in its own unit: an estimate by weight portions when the units differ, zero is out ([ADR 0104](../../decisions/0104-what-is-left-after-cooking.md)).
- "What is left?" proposes a stock with no amount one step down for vegetables, fruit, meat, poultry and seafood ([ADR 0104](../../decisions/0104-what-is-left-after-cooking.md)).
- In "What is left?" the member edits, updates in one change, skips or undoes; code works it out and no model is asked ([ADR 0104](../../decisions/0104-what-is-left-after-cooking.md)).
- "Scan" reads a product's barcode with the camera, or from a photo or a typed number ([ADR 0142](../../decisions/0142-barcode-scan-into-the-pantry.md), issue 480).
- Scan uses the browser's `BarcodeDetector`, else a zxing-wasm ponyfill the app serves itself, so it works on an iPhone ([ADR 0142](../../decisions/0142-barcode-scan-into-the-pantry.md)).
- Scan proposes one catalogue food, never asking a model: the one the household confirmed for that barcode before, else the one Open Food Facts's product matches by code ([ADR 0142](../../decisions/0142-barcode-scan-into-the-pantry.md)).
- Nothing scanned is stocked until the member presses Put in pantry, which remembers the barcode for the household ([ADR 0142](../../decisions/0142-barcode-scan-into-the-pantry.md)).
- The instance can switch Open Food Facts off with `OpenFoodFacts:Enabled` ([ADR 0142](../../decisions/0142-barcode-scan-into-the-pantry.md)).
- "From a receipt" in the menu: one to three photos of a shop receipt go to a model, which writes each food line as a plain food name, expanding the shop's abbreviations ([ADR 0143](../../decisions/0143-receipt-photo-into-the-pantry.md), issue 483).
- Code matches a receipt's foods as for a shelf photo and the same sheet lists them ticked; nothing is stocked until Put in pantry and the photos are never kept ([ADR 0143](../../decisions/0143-receipt-photo-into-the-pantry.md)).
- Own items in the member's words, typed in the add box and from the shopping list, a photo, a receipt and a barcode ([ADR 0167](../../decisions/0167-own-items-in-the-pantry.md), issue 531).
- An own item can be linked to a catalogue food, and counts on recipe lines the catalogue does not know ([ADR 0167](../../decisions/0167-own-items-in-the-pantry.md)).

## Not built

- Counts and amounts from a photo or a receipt.
- Crops.
- A confidence per food.
- UPC-E, GTIN-14 and QR codes.
- USDA Branded foods as a source.
- An amount from a product's pack size.
- Several barcodes in one sheet.
- An instance-wide cache of Open Food Facts answers.
- Forgetting a remembered barcode.
- An MCP tool for scanning.
- Amounts from the list's quantities.
- Taking an amount from several stocks of one food.
- Putting stock back when a cook is deleted.
- MCP `log_cook` proposing what is left.
- Shelf life by food and expiry nudges.
- Renaming, reordering and removing locations over MCP.
- An offline copy.
- A note on an item.
- The pantry and the remembered barcodes in the household export; the archive does not hold the shopping list or the week plan either.
- Remembering a barcode as an own item.
- Own items in the MCP planning context.
- Own items in what is left after cooking.
- Own items in use-it-up suggestions.
- Suggesting a food for an own item.

## Not checked

- "From a receipt" has not been tried on a real receipt or with a real model ([ADR 0143](../../decisions/0143-receipt-photo-into-the-pantry.md)).
