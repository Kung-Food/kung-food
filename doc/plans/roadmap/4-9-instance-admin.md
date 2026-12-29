# Instance admin

Phase 4, item 9. [Epic 450](https://github.com/Kung-Food/kung-food/issues/450), [plan 11](../11-instance-admin.md). A back office at `/admin` for a server many households use. It never shows a household's content.

## Built

- Slice 1, the admin shell: the first account becomes an instance admin, `Admin:FirstAdminEmail`, `grant-admin`, and `/admin` with an empty Overview ([ADR 0134](../../decisions/0134-instance-admin.md), issue 451).
- Slice 2, the accounts list: each account's created and last sign-in times, sign-in methods and households with roles, searched by email or name and paged ([issue 452](https://github.com/Kung-Food/kung-food/issues/452)).
- Slice 3: signing in again, granting and revoking admin, and the audit log, where admins see every action ([ADR 0136](../../decisions/0136-signing-in-again.md), issue 453).
- Slice 4: disabling and enabling an account ([ADR 0138](../../decisions/0138-session-checked-every-request.md), issue 454).
- Slice 5, sign-ups open or invite only: the admin Sign-ups page and one check where an account is created ([ADR 0141](../../decisions/0141-sign-up-mode.md), issue 455).
- An account made with a household invitation joins that household ([ADR 0141](../../decisions/0141-sign-up-mode.md)).
- Slice 6, sign-up invites: an admin makes, lists and revokes them on the Sign-ups page, recorded in Activity ([ADR 0144](../../decisions/0144-sign-up-invites.md), issue 456).
- A sign-up invite is a link that makes an account and a household of its own even when sign-ups are invite only, once, for 14 days ([ADR 0144](../../decisions/0144-sign-up-invites.md)).
- A sign-up invite is bound to an email when one is given, and optionally emailed when the server sends email ([ADR 0144](../../decisions/0144-sign-up-invites.md)).
- Slice 7, budgets: the Households page lists each household's owners, size and spend this month against its budget ([ADR 0145](../../decisions/0145-admin-households-and-model-budgets.md), issue 457).
- The Settings page (now Limits) saves the server's default monthly model budget with no restart; an admin gives one household its own budget or clears it ([ADR 0145](../../decisions/0145-admin-households-and-model-budgets.md)).
- A $0 budget turns built-in AI off and the account page says so; `Households.CreatedAt` is kept for new households ([ADR 0145](../../decisions/0145-admin-households-and-model-budgets.md)).
- Slice 8: an admin suspends or resumes a household from the Households page, and Activity records it ([issue 458](https://github.com/Kung-Food/kung-food/issues/458)).
- `ResolveCaller` refuses a member of a suspended household with `household-suspended` (403); a non-member still gets `no-such-household` ([issue 458](https://github.com/Kung-Food/kung-food/issues/458)).
- Access tokens and OAuth connections for a suspended household are refused as invalid tokens ([issue 458](https://github.com/Kung-Food/kung-food/issues/458)).
- A suspended household's public cookbook pages, cookbook shares, share links and calendar feed answer as missing ([issue 458](https://github.com/Kung-Food/kung-food/issues/458)).
- The member's chooser greys a suspended household, and the app says it is suspended when it is their only one ([issue 458](https://github.com/Kung-Food/kung-food/issues/458)).
- Slice 9, storage used: every blob a household stores is recorded with its size, and `/account` shows "Photos and files" ([ADR 0137](../../decisions/0137-storage-ledger.md), issue 459).
- The server backfills the ledger once and reconciles it with the bucket every day, reporting in its log and deleting nothing ([ADR 0137](../../decisions/0137-storage-ledger.md)).
- Slice 10, storage quotas: a household has its own quota, else the saved server default, else `Storage:HouseholdQuotaMb` (1 GB), 0 meaning no limit ([ADR 0150](../../decisions/0150-storage-quotas.md), issue 460).
- At the quota a photo, a file import and an archive restore (when larger than what is left) are refused with `storage-quota-reached` ([ADR 0150](../../decisions/0150-storage-quotas.md)).
- At the quota a web page's or Paprika file's photo is left off the recipe ([ADR 0150](../../decisions/0150-storage-quotas.md)).
- The Settings page saves the default quota; the Households page sets or clears a household's quota, shows what each stored and sorts by it ([ADR 0150](../../decisions/0150-storage-quotas.md)).
- `/account` reads "212 MB of 1 GB" ([ADR 0150](../../decisions/0150-storage-quotas.md)).
- Slice 11: an admin deletes a suspended household from the Households page by typing its name and signing in again ([ADR 0152](../../decisions/0152-deleting-a-household.md), issue 461).
- A durable job removes a deleted household's blobs, then its rows, cookbook shares both ways and OAuth grants, and Activity records the members and bytes ([ADR 0152](../../decisions/0152-deleting-a-household.md)).
- The household's row says "Deleting" until the job ends, and an account left with no household gets a new empty one when the web app next lists its households ([ADR 0152](../../decisions/0152-deleting-a-household.md)).
- Slice 12, the Overview: six tiles read in one call: accounts, households, the sign-up mode and open invites, the month's model spend, the storage used, the latest reconcile's findings ([issue 462](https://github.com/Kung-Food/kung-food/issues/462)).
- Slice 13, the server-wide model ceiling: the Settings page saves a monthly ceiling on what every household together may spend on built-in AI ([ADR 0155](../../decisions/0155-server-wide-model-ceiling.md), issue 463).
- An empty ceiling means none, and $0 pauses AI on the whole server ([ADR 0155](../../decisions/0155-server-wide-model-ceiling.md)).
- At the ceiling a model is not asked and the refusal is `model-ceiling-reached` (429); a household over its own budget still gets `model-budget-spent` ([ADR 0155](../../decisions/0155-server-wide-model-ceiling.md)).
- The account page reads "AI is paused on this server until 1 January (UTC)", and the Overview's spend tile shows the ceiling or when AI starts again ([ADR 0155](../../decisions/0155-server-wide-model-ceiling.md)).
- Slice 14: a person deletes their account from `/account`, and an admin from the account's row, each typing the email and signing in again ([ADR 0157](../../decisions/0157-deleting-an-account.md), issue 464).
- The households a deleted account was the only member of are suspended and deleted by the household deletion job ([ADR 0157](../../decisions/0157-deleting-an-account.md)).
- A deleted account that was an only owner among others gives way to the member who joined earliest, `HouseholdMembers.JoinedAt` ([ADR 0157](../../decisions/0157-deleting-an-account.md)).
- A deleted account's sign-ins, access tokens, OAuth connections and sessions end, what it made stays and reads "A former member", and Activity records `account-deleted` ([ADR 0157](../../decisions/0157-deleting-an-account.md)).
- Slice 15: an owner deletes the household in use from `/account` after seeing what goes, taking the export first, typing its name and signing in again ([ADR 0158](../../decisions/0158-an-owner-deletes-their-household.md), issue 465).
- One transaction marks a household its owner deletes suspended and deleting, and the same job as an admin's deletion removes it, with the owner as the actor in Activity ([ADR 0158](../../decisions/0158-an-owner-deletes-their-household.md)).
- Every other member of a household its owner deleted is told on their next visit "{Household} was deleted by {owner}." until they dismiss it ([ADR 0158](../../decisions/0158-an-owner-deletes-their-household.md)).
- The household list leaves out a household being deleted, so an account with none starts an empty one at once ([ADR 0158](../../decisions/0158-an-owner-deletes-their-household.md)).

## Not built

- Sign-ups: hiding "Create an account" links elsewhere when invite only.
- Sign-ups: allowed email domains.
- Sign-ups: resending an invite's email.
- Sign-ups: a history of used invites.
- Storage: deleting or repairing what the reconcile finds.
- Deleting a household: removing the objects a job racing the suspension may leave.
- Deleting an account: choosing the new owner in the dialog.
- Deleting an account: a grace period or undo.
- Deleting an account: telling the remaining members.
- An owner deleting a household: leaving a household, and removing a member.
- An owner deleting a household: telling members by email or push.
- An owner deleting a household: a grace period or undo.
