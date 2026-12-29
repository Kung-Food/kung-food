# Sending pages to import

Phase 4, item 2. [Epic 31](https://github.com/Kung-Food/kung-food/issues/31). Browser extension and share-target import; email-in.

## Built

- A bookmark offered on the import page hands the page open in the member's browser to Kung Food in a new tab ([ADR 0100](../../decisions/0100-importing-the-page-open-in-the-browser.md), issue 376).
- The page is imported after the member presses Get the recipe, with no fetch by the server ([ADR 0100](../../decisions/0100-importing-the-page-open-in-the-browser.md)).
- The installed app is offered in the share sheet where the browser supports a Web Share Target: Chrome and Edge, not iOS Safari ([ADR 0124](../../decisions/0124-sharing-to-the-installed-app.md), issue 431).
- A shared page or text opens the import page filled in, imported after the member presses Get the recipe ([ADR 0124](../../decisions/0124-sharing-to-the-installed-app.md)).
- On iOS, the docs site's Install the app page describes an Apple Shortcut the member makes in the share sheet, which opens the same import address.

## Not built

- Sharing files or photos.
- A shortcut file to download.
- The extension.
- Email-in.
- Sending the page's photo from the browser: the server still copies it.
