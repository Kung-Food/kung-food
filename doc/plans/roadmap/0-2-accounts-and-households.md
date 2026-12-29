# Accounts and households

Phase 0, item 2. [Epic 3](https://github.com/Kung-Food/kung-food/issues/3). Sign-in (passkeys, Google, password), households, members, eaters.

## Built

- Sign-in with a passkey, Google or an email and password, and a cookie session ([ADR 0006](../../decisions/0006-identity-stays-in-the-transport.md), [ADR 0015](../../decisions/0015-google-sign-in.md)).
- A household per new account.
- An owner's expiring single-use invitation link ([ADR 0014](../../decisions/0014-invitations.md)).
- An owner makes, copies and withdraws invitation links on `/account`, and a person opens one to join the household, signing in or creating an account first ([ADR 0140](../../decisions/0140-invitation-links-in-the-web-app.md), issue 478).
- Eaters with no login, such as a child, are added, renamed and removed on `/account` ([ADR 0058](../../decisions/0058-eaters-in-the-web-app.md), issue 221).
- An owner renames the household on `/account`, and every member sees the name there ([issue 282](https://github.com/Kung-Food/kung-food/issues/282)).
- Someone in more than one household chooses which one the app works in, on `/account`; the choice is kept on the device ([ADR 0068](../../decisions/0068-choosing-a-household.md), issue 287).
- A household just joined is where a person lands, and what is kept offline stays with its household ([ADR 0068](../../decisions/0068-choosing-a-household.md)).
- A signed-in account unlinks a Google sign-in on `/account`, and always keeps one way to sign in ([ADR 0074](../../decisions/0074-unlinking-google.md), issue 307).
- A visitor creates an account with a password and signs in with it ([ADR 0119](../../decisions/0119-sign-in-with-a-password.md), issue 415).
- A signed-in account sets, changes or removes its password on `/account` ([ADR 0119](../../decisions/0119-sign-in-with-a-password.md)).
- Five wrong passwords lock password sign-in for 15 minutes ([ADR 0119](../../decisions/0119-sign-in-with-a-password.md)).
- A visitor who forgot a password asks for a link by email and chooses a new one, which also brings back an account whose passkey is lost ([ADR 0120](../../decisions/0120-password-reset-by-emailed-link.md), issue 421).
- The server sends mail over SMTP when `Smtp:Host` is set; development and the tests use Mailpit ([ADR 0120](../../decisions/0120-password-reset-by-emailed-link.md)).
- An owner makes another member an owner, and any owner steps down while another remains, on `/account`; the last owner cannot ([ADR 0135](../../decisions/0135-household-owners.md), issue 466).

## Not built

- Verifying an email address.
- Checking a password against breached ones.
- Adding or removing a passkey on `/account`.
- Creating or leaving a household.
- Age or portion size for an eater.
- Turning an eater into a member.

## Not checked

- Real Google credentials for sign-in: everything so far runs against a stand-in provider. Setting up the real client is the owner's one-time step in [the web README](../../../src/KungFood.Web/README.md).
