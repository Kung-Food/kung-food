# Phase 0 checks and open decisions

What Phase 0 checked, what was skipped, and the decisions that were asked for before it started.

## Exit check

[issue 68](https://github.com/Kung-Food/kung-food/issues/68). A signed-in user sees a hard-coded recipe that scales correctly, on phone and desktop.

- The sample recipe, scale and units controls, offline use and the screen wake lock are built and checked in desktop Chrome with fixtures and a headless browser.
- [issue 113](https://github.com/Kung-Food/kung-food/issues/113) later replaced the sample recipe with recipes read from the API.
- The owner decided on 2026-12-07 to skip [the iPhone check](../phase-0-iphone-check.md). Its checklist is kept for whenever it is run.
- Unverified, not passed: offline use after reopening the installed app on a real iPhone.
- Unverified, not passed: the screen staying on, on a real iPhone.
- Nothing blocks on the real-iPhone check; iPhone behaviour stays unverified until someone runs it.

## Technical checks

[Epic 2](https://github.com/Kung-Food/kung-food/issues/2), recorded 2026-12-07: all three passed and no fallback was adopted. The answers are summarised in [the architecture plan](../01-architecture.md#answered-in-phase-0).

- Wolverine ([ADR 0001](../../decisions/0001-wolverine-for-messaging.md)).
- The image library ([ADR 0002](../../decisions/0002-managed-image-processing.md)).
- Aspire testing with its start-up times ([ADR 0016](../../decisions/0016-aspire-testing-starts-the-system.md)).

## Still open

None of these is a failed check.

- A genuine iPhone photo for the image check: the fixtures are Apple-encoded HEIC made from Android JPEGs ([ADR 0002](../../decisions/0002-managed-image-processing.md)). The owner supplies it.
- Real Google credentials for sign-in: see [accounts](0-2-accounts-and-households.md).

## Decisions asked for before Phase 0

- Decided: the frontend is Vue with Nuxt UI ([ADR 0003](../../decisions/0003-vue-frontend.md)).
- Decided: Mise layout, Market colours, Night Kitchen for cook mode and the dark theme ([plan 07](../07-ux-design.md)).
- Asked, no answer recorded here (decision 3): the hosting model, one hosted multi-household instance (assumed) or self-host only.
- Asked, no answer recorded here (decision 4): the hosting target, which decides the available Postgres extensions.
- Asked, no answer recorded here (decision 5): a real Paprika export file, and a few sample ReciMe PDFs and Skylight screenshots for import fixtures.
