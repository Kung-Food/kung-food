# A denser, cleaner look

Phase 4, item 7. [Epic 340](https://github.com/Kung-Food/kung-food/issues/340), six slices. [The design upgrade](4-11-design-upgrade.md) later redrew these screens.

## Built

- Control sizes that follow the pointer: 34 px with a mouse, 40 px drawn with a 44 px tap area on touch, set in `theme.css` and read by the wrappers; cook mode keeps its own ([ADR 0084](../../decisions/0084-control-sizes-follow-the-pointer.md), issue 341).
- The new green palettes for both themes, with cook mode's amber kept apart ([ADR 0084](../../decisions/0084-control-sizes-follow-the-pointer.md)).
- A faint outline on buttons, chips and options, the side bar ground, the soft green current destination in place of the saffron bar, and the saffron bars under titles removed ([ADR 0084](../../decisions/0084-control-sizes-follow-the-pointer.md)).
- Two wrappers, `AppIconButton` and `AppMenu` (destructive items last), shown on the gallery ([ADR 0084](../../decisions/0084-control-sizes-follow-the-pointer.md)).
- The side bar with the top 5 cookbooks and tags and their counts, and the phone's chip row ([ADR 0085](../../decisions/0085-side-bar-leads-to-cookbooks-and-tags.md), issue 342).
- The Filter sheet, the Add menu, recipe cards in a photo grid or rows, and the list's time and "cooked" line ([ADR 0085](../../decisions/0085-side-bar-leads-to-cookbooks-and-tags.md)).
- A store that reads the counts again when something changes on this device ([ADR 0085](../../decisions/0085-side-bar-leads-to-cookbooks-and-tags.md)).
- The recipe page: the photo beside the title, one line of facts, the buttons Cook, Plan, Add to shopping and Cooked this ([ADR 0086](../../decisions/0086-ingredients-first-and-one-line-editor.md), issue 343).
- The recipe page's menu has Edit, Cookbooks, History, Download and Delete; ingredients stay in view beside the method, and the weight note is behind an info button ([ADR 0086](../../decisions/0086-ingredients-first-and-one-line-editor.md)).
- The cookbooks page as tiles; the cookbook page with Add recipes, a menu, Remove from cookbook on each recipe and a Change order mode ([ADR 0086](../../decisions/0086-ingredients-first-and-one-line-editor.md)).
- History with Restore in a menu ([ADR 0086](../../decisions/0086-ingredients-first-and-one-line-editor.md)).
- The editor with a bar that sticks and one line for an ingredient, a group, a step and a note ([ADR 0086](../../decisions/0086-ingredients-first-and-one-line-editor.md)).
- The parts of an ingredient open only when asked for or when they need a check, and the texts are shorter ([ADR 0086](../../decisions/0086-ingredients-first-and-one-line-editor.md)).
- The shopping list with a one-line header: count, info button, add field, a menu with units, Put checked in pantry and Clear checked ([ADR 0087](../../decisions/0087-shopping-and-pantry-in-one-line-rows.md), issue 344).
- The shopping list's rows of checkbox, name, recipes in small type, amount and a menu, the whole row ticking the item, aisles in up to three columns ([ADR 0087](../../decisions/0087-shopping-and-pantry-in-one-line-rows.md)).
- The pantry with one Add a food field and a Put in choice, From a photo, and locations side by side ([ADR 0087](../../decisions/0087-shopping-and-pantry-in-one-line-rows.md)).
- A state button on each pantry row, and a row menu with Set amount, Move to and Remove ([ADR 0087](../../decisions/0087-shopping-and-pantry-in-one-line-rows.md)).
- A pantry menu with Add a location and Manage locations, a move of a stocked food that keeps its state and amount, and the text cuts ([ADR 0087](../../decisions/0087-shopping-and-pantry-in-one-line-rows.md)).
- The week plan with the week as the heading, icon buttons for the previous and next week, and Suggest meals as the one filled button ([ADR 0088](../../decisions/0088-the-week-at-a-glance.md), issue 345).
- The week plan's Add to shopping button and a menu with the calendar feed, which opens in a dialog ([ADR 0088](../../decisions/0088-the-week-at-a-glance.md)).
- The week plan in seven columns from 1280 px with today tinted and Add at the foot of each, the days one under the other below that ([ADR 0088](../../decisions/0088-the-week-at-a-glance.md)).
- A planned meal with its photo, name, time and scale, and a menu for Cook, Plan leftovers, Edit, Move and Remove ([ADR 0088](../../decisions/0088-the-week-at-a-glance.md)).
- The question after the day and its answers kept on the planned meal, `photo` and `totalMinutes` on the planned meal in the API, and the text cuts in the plan dialogs ([ADR 0088](../../decisions/0088-the-week-at-a-glance.md)).
- The account page as sections divided by lines (heading to the left from 1024 px) built of one-line rows, with no filled button on it ([ADR 0089](../../decisions/0089-account-and-import-in-rows.md), issue 346).
- People and their foods as one section: a row says the foods in one line, a menu has Foods, Rename and Remove, and the foods open in a dialog ([ADR 0089](../../decisions/0089-account-and-import-in-rows.md)).
- On the account page a one-line form for renaming and adding; Google, connections, tokens and the data as rows with their actions in menus or small buttons ([ADR 0089](../../decisions/0089-account-and-import-in-rows.md)).
- Make a token in a dialog with the made token shown on the page, and the shorter model usage ([ADR 0089](../../decisions/0089-account-and-import-in-rows.md)).
- Import with its notes behind an info button, the field with its Import button beside it, and the queue as rows with a menu for Discard ([ADR 0089](../../decisions/0089-account-and-import-in-rows.md)).
- A document's recipes as rows under one bar, and the source panel without a box or the host line ([ADR 0089](../../decisions/0089-account-and-import-in-rows.md)).
- Sign-in, register, consent, home and about with the explanations cut ([ADR 0089](../../decisions/0089-account-and-import-in-rows.md)).

## Not built

- Choosing or pinning the side bar's entries.
- Side bar counts that follow another device live.
- Body text size and page layouts.
