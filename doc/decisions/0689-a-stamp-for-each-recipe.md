# 0689: A stamp for each recipe tells a phone what to fetch again

Date: 2027-01-01. Area: mobile, recipes. Status: accepted.

## Context

Issue 689, a slice of the mobile app's second epic, Kung-Food/mobile#2 ([ADR 0214](0214-the-mobile-app-has-its-own-repository.md)). The app keeps every recipe of a household on the phone. A recipe's answer holds more than the recipe: who does not eat what, the household's weights, the cook log, the photo, a linked recipe's title and yield, and when the reader last opened it. The recipe list did not say which of them changed, so the app would have had to read each recipe again at every sync.

## Decision

1. **`GET .../recipes/stamps`** answers every recipe as `{ id, stamp }`, last saved first. **`GET .../recipes/copies?id=…`** answers at most 50 recipes, each as `{ id, stamp, recipe, listing }`. The phone fetches the copies whose stamp differs from the one it has.
2. **A stamp is a hash of the answer**: SHA-256 of the JSON of `{ recipe, listing }`, its first 16 bytes in base64url. It is made at the HTTP edge, because it is about what is sent. It is per person.
3. **One query, `ListRecipeCopies`, is behind both endpoints**, and builds `recipe` and `listing` with the helpers that reading and listing recipes use. What is read before those helpers is separate for each, so a test compares a copy with the two answers.
4. **Every list in the two answers has a fixed order**, or the same state would give two stamps. A list item's cookbook ids had none and are now by id.
5. **`apiLevel` is 2** ([ADR 0680](0680-a-server-says-its-api-level.md)).

## Not chosen

- A change time or sequence number kept by triggers or handlers. Every slice that touches an answer would have to remember it, and a release that changes the answer would not reach the phone.
- One paged endpoint with a cursor. It needs the same record of changes, and deletions too.
- The phone sending its stamps. The server would do the same work, on a request as long as the household is large.
- An ETag on each recipe. It is still one request for each recipe.

## Costs accepted

- Each sync reads all of the household's recipes. Measured on one developer laptop with invented recipes (12 lines, 8 steps), warm, without HTTP: the stamps of 1,000 recipes took 0.45 to 0.55 s and allocated 250 MiB; of 3,000, 1.0 s and 750 MiB. The copies of 50 of the 3,000 took 0.05 s and 21 MiB.
- A request for copies also reads the household's whole recipe list, photos, cookbooks and verdicts, once.
- A release that changes the answer, or how it is written as JSON, makes every phone fetch every recipe again.
