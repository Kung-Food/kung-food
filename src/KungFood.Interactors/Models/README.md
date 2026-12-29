# Models

What a household spends on model calls, and its own model key.

## Rules

1. The model key commands and query are for owners. They refuse a household that is not there, then a member who is not an owner, then a key that cannot be kept.
2. What each provider takes is `HouseholdModelKey.TryMake` in Domain.
3. No answer to a member holds the key: the query and the save answer `SavedHouseholdModelKey`, which has no place for it ([ADR 0198](../../../doc/decisions/0198-household-model-keys-sealed-in-the-data-source.md)). Keep the opened `ModelKeySecret` out of messages, answers and logs, and never put `SaveHouseholdModelKey` on a queue: a queued message is stored with the key readable.
4. A key that does not open is `NeedsSavingAgain`, never an error.
5. `ModelCaller` asks a household that has a key with that key, and never falls back to the server's ([ADR 0199](../../../doc/decisions/0199-asking-with-a-households-own-key.md)). A key that cannot be used is refused as `HouseholdModelKeyNotUsable`. The key is looked up when the job runs and no message carries it.
6. An address is kept only when `IPublicWeb` says it leads to a public server.
7. The budget and the ceiling hold only what the server's operator pays for ([ADR 0203](../../../doc/decisions/0203-own-key-calls-are-outside-the-budget.md)). `ModelCaller` looks for the household's key before either, and a new sum or count of `ModelCalls` compared with a limit leaves out rows with `WithHouseholdKey`.
8. A key test (`TestHouseholdModelKey`) asks with the stored key it read, through `ModelCaller.AskWithStoredKeyAsync`, so it can never reach the server's key. With none stored it is `NoHouseholdModelKey` and nothing is asked ([ADR 0206](../../../doc/decisions/0206-testing-a-households-own-key.md)).
9. `IModelGateway.RequestTimeout` is the longest one call takes (`Models:RequestTimeout`). A queued job that asks a model counts it into its time budget, through `ModelCaller.RequestTimeout`.
