# 0206: A household's saved key is tested with one real call

Date: 2026-12-26. Area: models, web app. Status: accepted. Built by issue 619, the fourth slice of epic 600.

## Context

An owner could not tell whether a key works before an AI job failed on it. The screen for the key ([ADR 0198](0198-household-model-keys-sealed-in-the-data-source.md), [0199](0199-asking-with-a-households-own-key.md)) needs a way to try it, to remove it, and admin words that stay true now that a household's own key is outside the limits ([ADR 0203](0203-own-key-calls-are-outside-the-budget.md)).

## Decision

1. **A test is one real call with the saved key**, recorded like any other as `TestHouseholdKey`. It never reaches the server's key: with no key saved it is refused, and the call takes the key that was read.
2. **Any answer in the form asked for passes.** It does not cover reading photos.
3. **The unsaved form is not testable.** The key would be sent twice, and an unsaved key would have to be handled where nothing keeps it.
4. **Removing asks in a dialog, not with Undo**, because the key cannot be given back.
5. **The admin words speak of the server's AI only**, since a household with a key is not held by them.
