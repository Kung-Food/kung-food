# 0663: A background job ends on its own time budget, so it can record that it failed

Date: 2026-12-29. Area: messaging, import, export. Status: accepted.

## Context

Issue 663. Wolverine 7.4.3 gives a message run from a queue 60 seconds unless its chain says otherwise. Past that it cancels the handler's token, the exception matches no error policy, and the message goes to the error queue at once: no retry, its outgoing messages dropped, and nothing runs it again. A restore or an import then says it is still running for good. [0033](0033-recipe-photos.md) met this for photo sizes.

A message sent with `InvokeAsync`, as controllers and MCP tools send theirs, has no such limit, only the caller's token. So only `RunArchiveRestore`, `FetchImport`, `BuildImportDraft` and `FetchImportImage` are concerned. The export and the other handlers that ask a model are left alone.

## Decision

1. **Each of the four has a budget of its own inside the handler** (`HandlerTimeBudget`, timed by the injected `TimeProvider`), and raises Wolverine's limit above any budget (an hour, the longest a budget may be, plus a minute). The budget ends first, while the handler's token is still alive to record the failure.
2. **The budgets:**

   | Job | Budget | Past it |
   |---|---|---|
   | `RunArchiveRestore` | 30 minutes (`ArchiveRules.RestoreBudget`) | Failed. What was added stays, its photos get their sizes, the upload is deleted |
   | `FetchImport` | 90 seconds (`ImportRules.FetchBudget`) | Failed, `TimedOut` |
   | `BuildImportDraft` | 2 minutes (`ImportRules.ReadBudget`) plus `Models:RequestTimeout` for each of the two calls it may make | Failed, `TimedOut` |
   | `FetchImportImage` | 1 minute (`ImportRules.ImageBudget`) | The photo is failed, `TimedOut`; the draft stays |

   The model's time is added because a model that uses all of it and then does not answer must still leave the draft that code read.
3. **A stop of the app is not a failure.** Wolverine waits `Durability.DrainTimeout` for running handlers, then cancels their token; the message stays in the inbox and runs again after a start. So a handler whose own token is cancelled rethrows. With that token alive, any other cancellation (the budget, or an HTTP client's own time limit) records the failure, and so does any failure once the budget is spent, because a cleanup can throw its own in place of the cancellation. An import that already has a draft is never failed for running out of time.
4. **A restore that runs again finishes what the stop left.** A restore found `Running` first sends `MakePhotoVariants` again for every photo of the household still `Processing`, because the first run's messages were lost, so they go out even when the second run then fails. One found `Done` or `Failed` sends them and does nothing else. The one recipe that was in flight gets the photo it lacks and the cook log entries it lacks, but only when it was made since the restore started and is not the same as one earlier in the archive: a recipe the household had before is never changed. Progress never goes down. Removing the upload after the outcome is recorded never fails the handler.

## Costs accepted

1. The summary of a resumed restore counts what the first run added as `alreadyHere`, and does not repeat what the first run could not read.
2. A budget that runs out between storing a blob and recording it can leave a blob no record names.
3. A new queued handler has to remember to take a budget; nothing checks it.
4. A recipe the member edited, renamed or deleted while the restore ran is added again if the app stops and starts.
5. After a timeout the recipe in flight may lack its photo or cook log, and bringing the file in again skips it as already here.
6. Records stuck before this change stay stuck, their messages being in the error queue. A restore that says it is running blocks a new one on the page. Added later: see [0666](0666-unexpected-failures-of-an-import.md).
7. A model limit of over 29 minutes meets the hour's cut, and such an import fails as `TimedOut`.
8. A stop in the moment between marking an import and sending its next message can still leave it waiting. Added later: a fetch run again now sends the reading; the first message of a start and the one for the photo can still be lost, see [0666](0666-unexpected-failures-of-an-import.md).
9. Cook log entries already there are counted, not compared: a cook the member logs on the recipe in flight between the stop and the start makes one archived entry be skipped.
10. After a page that was fetched but not read in time, the import page still suggests the bookmark, as it does for every `TimedOut`.

## Not chosen

1. **Retry policies.** A job that ran out of time would most likely run out again, and a restore of 30 minutes would hold its queue for hours.
2. **Failing the job when the app stops.** A deploy would fail every running restore and import, though the message is kept and can run.
3. **A number of seconds per handler in Wolverine's limit alone.** Past it Wolverine still moves the message to the error queue and the record still says it is running.
