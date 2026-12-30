# 0668: The files the mobile app takes from here have its app store permission

Date: 2026-12-29. Area: mobile, platform. Status: accepted.

## Context

Issue 668. The AGPL allows no further restrictions, and the App Store's terms add some. The mobile app's repository has an extra permission for that ([ADR 0202](0202-a-flutter-app-beside-the-web-app.md)); this one has none. The app will copy the API document, `theme.css` and the Kitchen's fixtures from here ([ADR 0214](0214-the-mobile-app-has-its-own-repository.md)), and port the Kitchen engine to Dart. Its icon is already made from `icon.svg`. The owner wrote all of them so far and may allow it. A change by someone else would come without the permission, and the app could not be put in a store with it.

## Decision

1. **The app stays AGPL with the permission for app stores.** Everyone may put it in a store, a fork too, and the source of a store build stays public.
2. **The files the app takes from here have the same permission.** [`LICENSE-APP-STORES.md`](../../LICENSE-APP-STORES.md) lists them, and a contribution to them comes with it. The rest stays plain AGPL.
3. **A file the app starts to take is added to that list first.**

## Costs accepted

1. The list is kept by hand. Nothing fails when the app takes a file that is not on it.
2. Someone may put their own app with the Kitchen engine in a store, as long as its source is public under the AGPL.

## Not chosen

1. **A contributor agreement and a second licence for store builds**, as Bitwarden has. Each contributor signs something, and the app in the store is no longer under the open source licence.
2. **The AGPL or a paid commercial licence**, as Element has. It is for selling licences, which Kung Food does not do.
3. **The permission for the whole repository.** The app does not need it.
