# Mobile app

Phase 4, item 14. For iPhone and Android, written in Flutter ([ADR 0202](../../decisions/0202-a-flutter-app-beside-the-web-app.md)).
It has its own repository, [Kung-Food/mobile](https://github.com/Kung-Food/mobile), with its epics, plan and status ([ADR 0214](../../decisions/0214-the-mobile-app-has-its-own-repository.md)).

## Built

- `/api` accepts the app's sign-in: the client `kungfood-app`, its consent page, the phones on `/account`, and the actions that stay in a browser ([ADR 0678](../../decisions/0678-the-api-accepts-the-mobile-apps-sign-in.md)).

## Not built

- The rest of what the app needs from the server, such as what a server says about itself. It is built here, as slices of the app's epics.
