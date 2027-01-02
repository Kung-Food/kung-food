# Design upgrade

Phase 4, item 11. [Epic 543](https://github.com/Kung-Food/kung-food/issues/543), [plan 12](../12-design-upgrade.md). Every screen redrawn with the food first, in 19 slices; the drawings are in [doc/design](../../design/README.md).

## Built

- All 19 slices are built, and the owner accepted the result on 2026-12-28.
- Slice 1: colours, type, the green bars and the count on Shopping ([ADR 0169](../../decisions/0169-green-bars-new-type-and-two-greens.md), issue 545).
- Slice 2: the side panel, Undo on a toast and drawn covers for a recipe with no photo ([ADR 0171](../../decisions/0171-side-panel-undo-on-a-toast-and-drawn-covers.md), issue 547).
- Slice 3: the recipe list with verdicts, quick filters and live counts ([ADR 0172](../../decisions/0172-the-recipe-list-shows-verdicts-and-filters-on-the-device.md), issue 549).
- Slice 4: the recipe page with its picture, the panel "How it went", "How was it?", the last note and timers on the steps ([ADR 0173](../../decisions/0173-the-recipe-page-and-how-it-went.md), issue 551).
- Slice 5: Tonight as the first page, now at `/tonight` ([ADR 0174](../../decisions/0174-tonight-is-the-first-page.md), issue 553).
- Slice 6: the week plan with its shelf of dinners, drag or press to place, the dinner panel and Suggest in a panel ([ADR 0175](../../decisions/0175-the-week-plan-has-a-shelf-and-a-panel.md), issue 555).
- Slice 7: the shopping list beside the week, what a held recipe adds, and choosing what to buy ([ADR 0176](../../decisions/0176-the-list-beside-the-week.md), issue 557).
- Slice 8: the shopping list by type or by dinner, the cart, one item in a panel, changing an amount, and putting away ([ADR 0177](../../decisions/0177-the-shopping-list-by-type-or-by-dinner.md), issue 559).
- Slice 9: the pantry with what to use first, what is low or out, and the add box in the header ([ADR 0178](../../decisions/0178-the-pantry-with-use-first-and-a-panel.md), issue 561).
- Slice 9: one pantry item in a panel with the recipes that use it ([ADR 0178](../../decisions/0178-the-pantry-with-use-first-and-a-panel.md)).
- Slice 10: cook mode with Get ready, one step, named timers, "How was it?" and "What is left?" ([ADR 0179](../../decisions/0179-cook-mode-get-ready-one-step-and-how-it-went.md), issue 563).
- Slice 11: the recipe page as the editor, Undo for every change and lines to check ([ADR 0180](../../decisions/0180-the-recipe-page-is-the-editor.md), issue 565).
- Slice 12: one box to bring in a recipe, and what waits on the list of unfinished imports ([ADR 0181](../../decisions/0181-one-box-to-bring-in-a-recipe.md), issue 567).
- Slice 12: choosing among several recipes in a panel, and the browser button in a panel ([ADR 0181](../../decisions/0181-one-box-to-bring-in-a-recipe.md)).
- Slice 12: checking an import, with the page's photo on the recipe, the source beside it with the lines to check highlighted and "You may already have it" ([ADR 0184](../../decisions/0184-check-an-import-with-its-photo-and-source.md), issue 575).
- Slice 12: the photo a recipe was read from shown beside it ([ADR 0185](../../decisions/0185-show-the-photo-while-checking-an-import.md), issue 580).
- Slice 13: a shelf of cookbook covers, sections named in place, side panels for adding, moving and sharing, and recipes marked as different ([ADR 0182](../../decisions/0182-a-shelf-of-covers-and-panels-for-a-cookbook.md), issue 569).
- Slice 14: another household's cookbook in the app's look: its cover, New, comment counts and food warnings on the cards ([ADR 0188](../../decisions/0188-a-shared-cookbook-in-the-apps-look.md), issue 587).
- Slice 14: saving with one press, comments in a side panel, What's new and a choice of household on joining ([ADR 0188](../../decisions/0188-a-shared-cookbook-in-the-apps-look.md)).
- Slice 15: the public page in the app's look: the cookbook as its book, times on the cards, drawn covers, ingredient amounts set apart, the app's colours and fonts in both themes ([ADR 0189](../../decisions/0189-the-public-page-in-the-apps-look.md), issue 585).
- Slice 16, menus: cards for the menus, a bar per dish that ends at serving, who a menu is for ([ADR 0190](../../decisions/0190-menus-as-cards-and-bars.md), issue 586).
- Slice 17: sign in, register, forgot and new password, the invitation and a welcome page on one layout, with the passkey as the main button ([ADR 0183](../../decisions/0183-sign-in-at-the-set-table.md), issue 568).
- Slice 17: the way used last kept on the device, one register form, switching the ways off when offline and "Show password" on every password field ([ADR 0183](../../decisions/0183-sign-in-at-the-set-table.md)).
- Slice 18: the account page with the people you cook for first, and the rest in rows with their values that open one side panel ([ADR 0187](../../decisions/0187-account-people-first-and-rows-that-open-panels.md), issue 577).
- Slice 18: a name that saves as it is left, and Undo for a food taken off ([ADR 0187](../../decisions/0187-account-people-first-and-rows-that-open-panels.md)).
- Slice 19: the admin pages in blue with their own bars, what needs a look first, and one side panel for each household or account ([ADR 0186](../../decisions/0186-admin-in-blue-with-what-needs-a-look-first.md), issue 579).
- Slice 19: Limits in place of Settings, and the log as sentences ([ADR 0186](../../decisions/0186-admin-in-blue-with-what-needs-a-look-first.md)).
- After it: a member chooses Tonight, Recipes or Shopping as the page the app opens on, saved on their account ([ADR 0219](../../decisions/0219-a-member-chooses-the-start-page.md), issue 649).
- After it: the phone's bottom bar starts with Recipes and ends with More, a menu with Cookbooks, Menus, Pantry and Account ([ADR 0685](../../decisions/0685-more-in-the-phones-bottom-bar.md), issue 685).

## Not built

- Import: the pages of a scanned PDF shown beside it.
- Import: the steps as written.
- Import: going from a highlighted line to it.
- Import: a linked recipe while checking.
- Import: sharing a file or photo.
- Import: several files at once except from Drive.
- Import: pasting a picture and taking a recipe's address along.
- Account: changing your own display name.
- Account: adding, naming or removing a passkey.
- Menus: a "Ready at" time.
- Menus: dragging a bar.
- Menus: shopping for a menu.
- Menus: using a past menu again.
- Menus: ticking off a step.
- Admin: telling an admin by email or push.
- Sign-in: a welcome for an account made with Google.
- Sign-in: a list of several people on one device.
- Sign-in: the consent page's new look.
- Shopping: changing an amount through the assistant.
- Shopping: Undo on the list.
- Shopping: taking a removed or swapped dinner's things off the list.
- Plan: dragging with a finger.
- Plan: swapping two days in one drag.
- Plan: typing a scale in the meal's panel.
- Plan: live updates.
