# Mobile app

The app for iPhone and Android, its plan and its epics are in [Kung-Food/mobile](https://github.com/Kung-Food/mobile): [the plan](https://github.com/Kung-Food/mobile/blob/main/doc/plan.md). Why: [ADR 0214](../decisions/0214-the-mobile-app-has-its-own-repository.md).

The slices the plan marks **Server** are built in this repository, each with its issue and pull request here:

- `/api` accepts the app's sign-in, and phones are listed on `/account`
- `GET /api/server` and the API level, with a check for breaking changes
- Recipes changed since a point in time
- Pantry adds, cook log entries, imports and new recipes that are safe to send twice
