# Cook mode

Phase 1, item 7. [Epic 16](https://github.com/Kung-Food/kung-food/issues/16). Basic cook mode.

## Built

- One step at a time in large type with that step's ingredients at the chosen scale, and large Back and Next (also keys and swipe) ([ADR 0039](../../decisions/0039-cook-mode.md), issue 182).
- The whole list with check-offs, the screen kept on, resume, and offline for a recipe already opened ([ADR 0039](../../decisions/0039-cook-mode.md)).
- Timers found in step text, several at once, kept for the session, with a sound and vibration when one ends ([ADR 0040](../../decisions/0040-cook-mode-timers.md), issue 184).
- A scale control that changes the amounts at once, keeps the step, check-offs and timers, and shares the recipe page's chosen scale ([ADR 0039](../../decisions/0039-cook-mode.md), issue 288).
- Redrawn: a Get ready stage, one step with what comes next, and timers named by their ingredient ([ADR 0179](../../decisions/0179-cook-mode-get-ready-one-step-and-how-it-went.md), issue 563).
- "How was it?" and "What is left?" at the end ([ADR 0179](../../decisions/0179-cook-mode-get-ready-one-step-and-how-it-went.md)).
- A step also lists the ingredients it names without an `@` link ([ADR 0196](../../decisions/0196-ingredients-named-in-a-step-are-found-when-shown.md), issue 599).

## Not built

- Voice.
- An alert when the app is closed (push).

## Not checked

- The sound and the locked-screen behaviour on a real phone: open from Phase 0 and from the timers.
- Offline cook mode on a real iPhone: open from Phase 0, see [the Phase 0 checks](0-checks-and-decisions.md).
