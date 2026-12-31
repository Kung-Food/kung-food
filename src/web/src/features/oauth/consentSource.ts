import { answerOAuthConsent, getOAuthConsent, type OAuthConsentDetail } from '@/api'

export interface ConsentRequest {
  clientId: string
  redirectUri: string
  scope: string
  /** What the Kung Food app calls its phone; empty from any other app. */
  phoneName: string
  /** The query string exactly as the app sent it, without the question mark. */
  query: string
}

export async function loadConsent(request: ConsentRequest): Promise<OAuthConsentDetail> {
  return (await getOAuthConsent({ query: { clientId: request.clientId, redirectUri: request.redirectUri, scope: request.scope, phoneName: request.phoneName || undefined } })).data
}

export async function answerConsent(request: ConsentRequest, allow: boolean, householdId?: string, permissions?: string[]): Promise<void> {
  await answerOAuthConsent({ body: { query: request.query, allow, householdId, permissions } })
}

/** The answer is kept in a cookie; the server's own endpoint, not this app, then sends the member back to the app. */
export const continueAuthorization = (query: string) => window.location.assign(`/oauth/authorize?${query}`)
