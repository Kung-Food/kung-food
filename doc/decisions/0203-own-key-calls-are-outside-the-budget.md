# 0203: A call on a household's own key is outside the budget and the ceiling

Date: 2026-12-26. Area: models. Status: accepted. Built by issue 607, the third slice of epic 600.

## Context

[ADR 0199](0199-asking-with-a-households-own-key.md) answers a household's AI jobs with its own key, but still holds them to the household's budget ([ADR 0023](0023-model-gateway.md)) and the server's ceiling ([ADR 0155](0155-server-wide-model-ceiling.md)), and counts their cost towards both. The household pays for those calls, not the server's operator.

## Decision

1. **The limits hold what the operator pays**, so `ModelCaller` looks up the household's key first. It reads the budget and the ceiling only for a household with none.
2. **A key that does not open is still the household's.** Its calls are refused as needing saving again, not held to the budget.
3. **Each call is marked**, `ModelCalls.WithHouseholdKey`, rather than recorded with a cost of $0, so its tokens and price stay on record.
4. **Calls recorded before the mark count as the server's**, because nothing says who paid them.
5. **Every figure compared with a limit leaves own-key calls out**, the admin's included: the household's spend and number of calls, the server-wide total, the households list and its sort by spend, and the Overview.
6. **A household's usage answers `usesHouseholdKey`**, with `budgetSpent` and `serverPaused` false.

## Consequences

1. Nobody is shown what an own key cost. Its provider shows that.
2. The admin does not see which households have a key of their own.
3. A household that spent its budget before adding a key is still listed as at its limit on the Overview until the month ends.
