# A household's own model key

Phase 4, item 13. [Epic 600](https://github.com/Kung-Food/kung-food/issues/600), in four slices.

## Built

- Slice 1: an owner saves a key for Anthropic, OpenAI, Bedrock or an OpenAI-compatible service through the API; it is sealed in the database and never given back ([ADR 0198](../../decisions/0198-household-model-keys-sealed-in-the-data-source.md), issue 601).
- Slice 2: a household with a key has its AI jobs answered with it, with no fallback to the server's, and an address it gives must be public ([ADR 0199](../../decisions/0199-asking-with-a-households-own-key.md), issue 605).
- Slice 3: neither the budget nor the ceiling holds such a household, and its calls count towards neither ([ADR 0203](../../decisions/0203-own-key-calls-are-outside-the-budget.md), issue 607).
- Slice 4: an owner adds, tests, replaces and removes the key on the account page ([ADR 0206](../../decisions/0206-testing-a-households-own-key.md), issue 619).
- An owner may also name the model for Anthropic and Bedrock, which otherwise use the built-in one ([ADR 0216](../../decisions/0216-a-household-may-name-the-model-for-any-provider.md)).

## Not checked

- A real key with each provider.
