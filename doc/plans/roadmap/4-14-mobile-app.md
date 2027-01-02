# Mobile app

Phase 4, item 14. For iPhone and Android, written in Flutter ([ADR 0202](../../decisions/0202-a-flutter-app-beside-the-web-app.md)).
It has its own repository, [Kung-Food/mobile](https://github.com/Kung-Food/mobile), with its epics, plan and status ([ADR 0214](../../decisions/0214-the-mobile-app-has-its-own-repository.md)).

## Built

- `/api` accepts the app's sign-in: the client `kungfood-app`, its consent page, the phones on `/account`, and the actions that stay in a browser ([ADR 0678](../../decisions/0678-the-api-accepts-the-mobile-apps-sign-in.md)).
- `GET /api/server` says the product and the API levels. A check for changes that break a released app is in `Test-Web`, and is skipped until there is a copy to compare with ([ADR 0680](../../decisions/0680-a-server-says-its-api-level.md)).
- A stamp for each recipe and an endpoint that gives many recipes at once, so that a phone keeps a copy of a household's recipes ([ADR 0689](../../decisions/0689-a-stamp-for-each-recipe.md)).

## Not built

- The kept copies of what released apps use, in `src/web/released-apps/`. The first is made at the first store release.
- The rest of what the app needs from the server. It is built here, as slices of the app's epics.
