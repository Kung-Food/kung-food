# 0680: A server says its API level, and a check guards released apps

Date: 2026-12-31. Area: mobile, platform. Status: accepted.

## Context

Issue 680, a slice of the mobile app's first epic ([ADR 0214](0214-the-mobile-app-has-its-own-repository.md)). A phone app is updated by a store and a server by its owner, so the two will differ. The app has to know whether it works with a server, and a change to the API must not break a released app without anyone deciding it.

## Decision

1. **`GET /api/server`, for anyone**, answers `{ "product": "kung-food", "apiLevel": 1, "oldestAppLevel": 1 }`, with `Cache-Control: no-store`. `product` tells a Kung Food server from a wrong address. There is no version, since a version tells a stranger what to attack.
2. **An app written for level N works here when `oldestAppLevel <= N <= apiLevel`.** Below it the app needs an update; above it the server does. The second number is there from the first day, because a released app cannot be taught it later.
3. **The levels are constants** in `ApiLevels`, which says when each is raised: `apiLevel` for what an app will need or has lost, `oldestAppLevel` when an older app loses something it uses.
4. **A check in `Test-Web`** compares `src/web/openapi.json` with kept copies, `src/web/released-apps/<level>.json`: one for each level a supported released app is written for, the document of that app with only the paths it uses. The lowest must be `oldestAppLevel`, none may be above `apiLevel`, and each must hold an operation.
5. **The check is skipped until the first store release**, when there is no copy. A copy is made at a release from that release's `openapi.json`: the `paths` the app uses (the schemas may stay), saved under the level the app is written for. When two releases share a level, the copy holds the paths of both. An app that is dropped has its copy deleted and `oldestAppLevel` raised.
6. **A new enum value or `null` in something the app reads counts as a break**, because a generated client may refuse it. This is loosened if the app proves it copes.

## Not chosen

- A version string. It names what to attack, and says less than the two numbers about which apps work.
- One copy, of the oldest app. It would miss a change to something only a newer app uses.
- oasdiff. We found support for OpenAPI 3.0 and 3.1 stated, not for the 3.2 document we serve, and it is one more binary to pin.
- A copy of the whole document. It would freeze what only the web app uses.

## Costs accepted

- We maintain the comparer.
- The check may report a change that breaks no app, such as a new kind in a polymorphic type. It prefers that to missing one.
- It sees only what the document says. ASP.NET Core writes a list or dictionary of nullable values as if they were never null, and an enum sent as a number as a plain integer.
- A deleted copy is noticed only when it was the lowest and others remain.
- It does not look at response headers, access policies, or two path parameters that swap places.
- It does not see a change of meaning with the same shape, or the names of problems.
- Nothing but the reviewer notices a forgotten raise of `apiLevel`.
- A server from before this answers 404, and the app cannot tell it from another site.
