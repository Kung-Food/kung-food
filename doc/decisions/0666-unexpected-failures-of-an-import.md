# 0666: An import whose job fails unexpectedly ends as failed

Date: 2026-12-29. Area: import, messaging. Status: accepted.

## Context

Issue 666. [0663](0663-time-budgets-for-background-jobs.md) made an import that runs out of time end as failed. `FetchImport` and `BuildImportDraft` caught only failures that came from time, so an error of the blob store or a defect sent the message to the error queue. Nothing ran it again, and the import said "Being read" for good.

## Decision

1. **Any failure of the handler's work but a stop of the app fails the import**, as `TimedOut` or else as `Unexpected`.
2. **A store error is not retried first.** The storage clients retry some passing errors on their own, and the member can try again at once.
3. **A failure that cannot be recorded is retried.** The handler then throws, and `FetchImport` and `BuildImportDraft` run again after 5 seconds, 30 seconds and 2 minutes. A `FetchImport` that finds its import already `Fetched` sends `BuildImportDraft` again, because the first run may have marked it and failed before sending.
4. **One conditional update records every failure**, an ordinary refusal such as `NeedsModel` too, and it touches only an import that is `Queued` or `Fetched`. A second reading that gives nothing leaves the draft; before, it failed the import and dropped it.
5. **A migration fails the records already stuck:** imports `Queued` or `Fetched`, and restores `Queued` or `Running`, that started more than a day before it runs.

## Costs accepted

1. A fault that lasts longer than the 2 minutes 35 seconds of waits, while the message store still answers, leaves the import waiting.
2. The next message of a step is stored after its handler has succeeded. When the database refuses it four times within half a second, Wolverine logs it, drops it and counts the step as done, so the import waits for good. Wolverine's `PersistOutgoingMessagesBeforeCompletion` would make that a failure, but for the messages of every slice.
3. A page that was stored but not recorded leaves a stored copy that no import names, and it counts towards the household's quota.
4. A reading that is run again asks the model again.
5. A fetch delivered twice while its import is `Fetched` can have it read twice, and the second reading replaces the draft, with what "Retry with AI" had put in it. Of two at the same moment, one that reads nothing can fail the import before the other drafts it.
6. The upload of a stuck restore stays stored and counts towards the household's quota.
7. A photo's and a restore's own failure record has no such retry. A photo whose `FetchImportImage` was never sent, after a stop or a lost answer of the database, says it is being fetched for good; the import can be saved without it.
8. An import or a restore that has been queued for over a day while the app was down is failed by the migration.
9. "Try again" is not a button for a recipe chosen from a document: a failed one stays chosen, as after `TimedOut`, until the member discards it.
10. A version from before this one cannot read an import that failed as `Unexpected`.

## Not chosen

- **Wolverine retries before failing the import.** They delay what the member can do at once.
- **A recurring check for stuck jobs.** The handlers now record their own failures and the records left from before are failed once; what can still get stuck (1, 2 and 7 above, and a stop before the first message of a start is stored) is rare.
