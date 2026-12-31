# 0678: The API accepts the mobile app's sign-in, and a lost answer keeps it

Date: 2026-12-30. Area: auth, mobile, MCP. Status: accepted.

## Context

Issue 678, a slice of the mobile app's first epic ([ADR 0214](0214-the-mobile-app-has-its-own-repository.md)). The app signs in to a server once and stays signed in. The server already is an OAuth authorization server ([ADR 0080](0080-oauth-authorization-server.md)), for assistants at `/mcp`, with rotating refresh tokens and a 30-second reuse leeway. A phone loses answers: it goes through a tunnel, or the system stops the app while a renewal is on its way. Under that rule the next try, minutes or days later, would sign the phone out.

## Decision

1. **One client the server knows by itself**: `kungfood-app`, public, code flow with PKCE S256, redirect `dev.kungfood.app:/signed-in`, resource `<origin>/api`, scope `offline_access` only. No metadata document is fetched, and it does not count towards the 500 clients. A metadata client cannot ask for `/api`, nor the app for `/mcp`.
2. **The consent page is always shown**, with the phone's name (cleaned, at most 60 characters) and the account. There is no household and no permission to choose: the sign-in is for the account.
3. **`/api` takes the token** through its own scheme, only for a request with a bearer and no session cookie, and asks on every request whether the account may sign in ([ADR 0138](0138-session-checked-every-request.md)). `/mcp` and `/api` each demand their own audience.
4. **The `BrowserSession` policy** keeps what changes who may get in, or destroys, in the browser: ways to sign in, passwords, deleting, owners, access tokens, the model key, consent, connections, phones. Admin answers 404.
5. **Lifetimes, for this client only**: access token 1 hour, refresh token 365 days from its last use. A renewal moves the presented token's own expiry on as well, so a token whose answer was lost is good for a year from that try.
6. **Renewal.** OpenIddict does not redeem a presented refresh token of this client. Each refresh token records, in a claim no access token carries, the token it was given for, and the sign-in records the token used last:

   | Presented | Answer |
   |---|---|
   | the one used last | a new pair, however late: the answer was lost |
   | one that was given for the one used last | a new pair, and it becomes the one used last |
   | one replaced within the last 30 seconds | refused, and the sign-in goes on: a late copy of an old request |
   | any other | refused, and the sign-in ends with all its tokens: two holders have used it |

   The first two rows are one conditional `UPDATE` (`the last is the presented one, or the one it was given for`), so the same renewal twice at once succeeds twice and two tokens given for one succeed once. In the same transaction the token that was replaced is redeemed through OpenIddict, so OpenIddict's own rule ends the sign-in when it is used again after 30 seconds, and the presented token's expiry is moved on. A late copy arriving meanwhile waits for the row and then finds its token redeemed; a failure leaves all three undone.
   Ending a sign-in revokes its authorization, which refuses every token of it. The token rows are left to the pruning: revoking them would make a renewal that is issuing its new ones at that moment fail with a 500.
7. **Revoking the refresh token at `/oauth/revoke` signs the phone out**: the sign-in ends, and no token of it works. This runs before OpenIddict revokes the token and goes on when the connection drops, so a failure leaves the token good to try again with. Other clients keep today's behaviour.
8. **A phone is listed once the app has exchanged its code.** Consent alone keeps only the name.

## Not chosen

- **Not rotating the app's refresh token.** A copied token would then work beside the phone for a year and nothing would notice.
- **A longer leeway.** No length is right: an answer lost is found out when the phone is next used, which may be months later, and every extra second is time a copied token goes unnoticed.

## Costs accepted

1. A copied refresh token used before the phone's next renewal is noticed only when the phone renews. Until then the thief holding the token used last can go on presenting it, as a lost answer would.
2. A row stays for each renewal's tokens. The daily pruning takes one that was made more than 14 days ago and can no longer be used, counting from when it was made and not from when it was replaced. A token given and never used, the sibling of the one the phone kept, stays valid until it expires, and its row with it.
3. Once a replaced token's row is pruned, which for a token more than 14 days old is the next daily run, presenting it is refused as unknown and no longer ends the sign-in.
4. Any app that claims the `dev.kungfood.app` scheme can start a sign-in of its own. Only the consent page guards against that.
5. A consent whose code was never exchanged, and a phone unused for over a year, keep their grant row. It holds no usable token.

## Not covered

- Resetting a password does not end phones, as it does not end browser sessions; a member signs a phone out on `/account`.
- A live connection already open is not closed when a phone is signed out, as for cookies.
- A phone wiped and signed in again is listed twice; the last use tells them apart.
- The app can still make things that outlive its sign-in: invitations, public links, cookbook share links and the calendar feed address.
