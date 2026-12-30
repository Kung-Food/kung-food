# 0202: A Flutter app for iPhone and Android beside the web app

Date: 2026-12-26. Area: mobile. Status: accepted. Added later: see [ADR 0214](0214-the-mobile-app-has-its-own-repository.md); the app is in its own repository. Added later: see [ADR 0668](0668-app-store-permission-for-shared-files.md); the files the app takes from here have the permission of point 6 too.

## Context

[The vision](../plans/00-vision-and-scope.md) left a native app out until sharing on iOS proved essential. It has: the installed web app is a share target only in Chromium ([ADR 0124](0124-sharing-to-the-installed-app.md)), so on an iPhone a recipe cannot be shared to Kung Food. The web app also keeps offline only the recipes that were opened, and cannot ring a timer on a locked phone.

## Decision

1. **A native app for iOS and Android, written in Flutter, in `src/mobile`.** It uses the same HTTP API as the web app. The owner chose Flutter.
2. **It has what is used in the kitchen and the shop.** Account management opens in the browser, and admin stays in the web app.
3. **The web app stays the whole product** and stays installable.
4. **The Flutter version is pinned with FVM** and used through it everywhere.
5. **Parts that run outside the app are native code** (the iOS share extension, widgets), since they get little memory.
6. **`src/mobile` carries an extra permission** under section 7 of the AGPL for distribution through app stores. The rest of the repository does not.

The design and the slices are in [plan 13](../plans/13-mobile-app.md).

## Costs accepted

1. A second front end: a screen both have is changed twice.
2. A third port of the Kitchen engine, in Dart, held to the same golden fixtures.
3. The API can no longer change freely once the app is in the stores, because phones and servers are updated at different times.
4. Store accounts, review and signing keys, which only the owner can hold.

## Not chosen

1. **The web app in a native shell (Capacitor).** Least code and one front end, and a share extension could be added. But offline storage and every screen would still be the web app's, which is what falls short on iOS.
2. **Swift and Kotlin apps.** The best fit with each phone, and every screen written twice more.
3. **An Apple Shortcut for sharing.** It covers one of the reasons, and each person has to install and set it up by hand.
