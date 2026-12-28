import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import {
  ApiProblem,
  beginRegistration,
  beginSignIn,
  finishRegistration,
  finishSignIn,
  getSignedInAccount,
  onUnauthorized,
  registerWithPassword as registerWithPasswordApi,
  signInWithPassword as signInWithPasswordApi,
  setStartPage,
  signOut as endSession,
  type AccountSummary,
  type JsonElement,
  type StartPage,
} from '@/api'
import { limitRequestTime } from '@/api/limitRequestTime'
import { pendingSignUpInvite } from '@/features/invitations/pendingInvitation'
import { bindOfflineAccount, clearOffline } from '@/features/offline/offlineStore'
import {
  forgetGooglePress,
  forgetLastSignIn,
  hasPressedGoogle,
  keepLastSignIn,
  readLastSignIn,
  renameLastSignIn,
  type SignInWay,
} from './lastSignIn'
import { createPasskey, getPasskey, PasskeyError, requirePasskeys } from './passkeys'

export type SessionStatus = 'unknown' | 'signedIn' | 'signedOut' | 'unreachable'

export type SignInFailure = {
  message: string
  field?: 'email' | 'displayName' | 'password'
  /** The server refused to create an account at all: it is invite only, or the invitation cannot be used. */
  refusal?: 'sign-ups-closed' | 'invitation-not-usable' | 'invitation-for-another-email'
}

const offlineTimeout = 5000
const signedInHint = 'kf-signed-in'
const startPageKey = 'kf-start-page'
const startPages: readonly StartPage[] = ['Tonight', 'Recipes', 'Shopping']

/** The page a stored or received value names; a value this version does not know is Tonight. */
const readAsStartPage = (value: unknown): StartPage => startPages.find((page) => page === value) ?? 'Tonight'

/** One account's presses of the start page, from entering to leaving, sent one after another. */
type StartPageQueue = { accountId: string; presses: number; sending: Promise<unknown> }

const unreachable: SignInFailure = { message: 'Could not reach Kung Food. Check your connection and try again.' }

export function toFailure(error: unknown): SignInFailure {
  if (error instanceof PasskeyError) return { message: error.message }
  if (!(error instanceof ApiProblem)) return unreachable
  const message = error.detail ?? 'Something went wrong. Try again.'
  if (error.type === 'urn:kungfood:problem:email-taken' || error.type === 'urn:kungfood:problem:email-invalid')
    return { field: 'email', message }
  if (error.type?.startsWith('urn:kungfood:problem:display-name-')) return { field: 'displayName', message }
  if (error.type === 'urn:kungfood:problem:password-invalid') return { field: 'password', message }
  if (error.type === 'urn:kungfood:problem:sign-ups-closed') return { refusal: 'sign-ups-closed', message }
  if (error.type === 'urn:kungfood:problem:invitation-not-usable') return { refusal: 'invitation-not-usable', message }
  if (error.type === 'urn:kungfood:problem:invitation-for-another-email')
    return { refusal: 'invitation-for-another-email', message }
  return { message }
}

function remember(signedIn: boolean) {
  try {
    if (signedIn) localStorage.setItem(signedInHint, '1')
    else localStorage.removeItem(signedInHint)
  } catch {
    // Storage can be unavailable; the hint only helps offline.
  }
}

function readSignedInHint() {
  try {
    return localStorage.getItem(signedInHint) === '1'
  } catch {
    return false
  }
}

/** Keeps the start page for opening the app offline, or forgets it. */
function keepStartPage(page: StartPage | null) {
  try {
    if (page) localStorage.setItem(startPageKey, page)
    else localStorage.removeItem(startPageKey)
  } catch {
    // Storage can be unavailable; the copy only helps offline.
  }
}

function readKeptStartPage() {
  try {
    return readAsStartPage(localStorage.getItem(startPageKey))
  } catch {
    return 'Tonight'
  }
}

export const useSessionStore = defineStore('session', () => {
  const status = ref<SessionStatus>('unknown')
  const account = ref<AccountSummary | null>(null)
  const hinted = ref(readSignedInHint())
  const choseToLeave = ref(false)
  const keptStartPage = ref<StartPage>(readKeptStartPage())
  /** The start page pressed last, while the server has not answered for it. */
  const pressedStartPage = ref<StartPage | null>(null)
  let queue: StartPageQueue | null = null
  let startPageSaves = 0
  let loading: Promise<void> | null = null
  let latest: AbortController | null = null

  const isInstanceAdmin = computed(() => account.value?.isInstanceAdmin === true)
  const mayWorkOffline = computed(() => status.value === 'unreachable' && hinted.value)

  const startPage = computed<StartPage>(
    () => pressedStartPage.value ?? (account.value ? readAsStartPage(account.value.startPage) : keptStartPage.value),
  )

  function rememberStartPage(page: StartPage | null) {
    keptStartPage.value = page ?? 'Tonight'
    keepStartPage(page)
  }

  /** Drops the presses not yet answered, so their answers change nothing and those not sent stay unsent. */
  function dropStartPagePresses() {
    queue = null
    pressedStartPage.value = null
  }

  function enter(next: AccountSummary) {
    if (queue && queue.accountId !== next.id) dropStartPagePresses()
    rememberStartPage(readAsStartPage(next.startPage))
    account.value = next
    status.value = 'signedIn'
    hinted.value = true
    choseToLeave.value = false
    pendingSignUpInvite.forget()
    remember(true)
    void bindOfflineAccount(next.id)
  }

  function enterBy(way: SignInWay, next: AccountSummary) {
    forgetGooglePress()
    keepLastSignIn(next, way)
    enter(next)
  }

  function dropQuestion() {
    latest?.abort()
    latest = null
    loading = null
  }

  function enterFromThisPage(way: SignInWay, next: AccountSummary) {
    dropQuestion()
    enterBy(way, next)
  }

  function recordFoundSession(found: AccountSummary) {
    if (hasPressedGoogle()) return enterBy('google', found)
    const kept = readLastSignIn()
    if (kept && kept.accountId !== found.id) forgetLastSignIn()
    else renameLastSignIn(found)
    enter(found)
  }

  function leave() {
    if (account.value) renameLastSignIn(account.value)
    account.value = null
    status.value = 'signedOut'
    hinted.value = false
    remember(false)
    dropStartPagePresses()
    rememberStartPage(null)
    return clearOffline()
  }

  onUnauthorized(() => {
    if (status.value === 'signedIn') void leave()
  })

  function load() {
    loading ??= ask()
    return loading
  }

  /** Asks anew, replacing the question in flight. */
  function reload() {
    latest?.abort()
    loading = ask()
    return loading
  }

  /** A question that has been replaced writes nothing, and ends when the newer one does. */
  async function ask(): Promise<void> {
    const controller = new AbortController()
    latest = controller
    const giveUp = setTimeout(() => controller.abort(), offlineTimeout)
    const savesBefore = startPageSaves
    try {
      const { data } = await getSignedInAccount({ signal: controller.signal })
      // A start page saved since the question was sent is newer than the answer.
      const savedSince = startPageSaves !== savesBefore && queue?.accountId === data.id
      if (controller === latest) recordFoundSession(savedSince ? { ...data, startPage: keptStartPage.value } : data)
    } catch (error) {
      if (controller !== latest) {
        // Superseded: the newer question or the sign-in says what is so.
      } else if (error instanceof ApiProblem && error.status === 401) {
        forgetGooglePress()
        void leave()
      } else {
        account.value = null
        status.value = 'unreachable'
      }
    } finally {
      clearTimeout(giveUp)
    }
    if (controller !== latest) return loading ?? undefined
    loading = null
  }

  async function register(email: string, displayName: string, invitation?: string): Promise<SignInFailure | null> {
    try {
      requirePasskeys()
      const { data: options } = await beginRegistration({ body: { email, displayName, invitation } })
      const credential = await createPasskey(options)
      const { data } = await finishRegistration({
        body: credential as JsonElement,
        headers: invitation ? { 'X-KF-Invitation': invitation } : undefined,
      })
      enterFromThisPage('passkey', data)
      return null
    } catch (error) {
      return toFailure(error)
    }
  }

  async function signIn(): Promise<SignInFailure | null> {
    try {
      requirePasskeys()
      const { data: options } = await beginSignIn()
      const credential = await getPasskey(options)
      const { data } = await finishSignIn({ body: credential as JsonElement })
      enterFromThisPage('passkey', data)
      return null
    } catch (error) {
      return toFailure(error)
    }
  }

  async function registerWithPassword(
    email: string,
    displayName: string,
    password: string,
    invitation?: string,
  ): Promise<SignInFailure | null> {
    try {
      const { data } = await registerWithPasswordApi({ body: { email, displayName, password, invitation } })
      enterFromThisPage('password', data)
      return null
    } catch (error) {
      return toFailure(error)
    }
  }

  async function signInWithPassword(email: string, password: string): Promise<SignInFailure | null> {
    try {
      const { data } = await signInWithPasswordApi({ body: { email, password } })
      enterFromThisPage('password', data)
      return null
    } catch (error) {
      if (error instanceof ApiProblem && error.type === 'urn:kungfood:problem:sign-in-failed')
        return { field: 'password', message: 'That email and password do not match.' }
      return toFailure(error)
    }
  }

  /** Sends one press, unless the account it was made for has been left. Only the last press reports a failure. */
  async function sendStartPage(page: StartPage, press: number, from: StartPageQueue): Promise<SignInFailure | null> {
    if (from !== queue) return null
    try {
      await setStartPage({ ...limitRequestTime(), body: { startPage: page } })
    } catch (error) {
      if (from !== queue || press !== from.presses) return null
      pressedStartPage.value = null
      return toFailure(error)
    }
    if (from !== queue) return null
    startPageSaves++
    if (account.value) account.value = { ...account.value, startPage: page }
    rememberStartPage(page)
    if (press === from.presses) pressedStartPage.value = null
    return null
  }

  /** Shows the page at once and saves it, one press after another, going back to the saved page when the last one fails. */
  function chooseStartPage(page: StartPage): Promise<SignInFailure | null> {
    const accountId = account.value?.id
    if (!accountId) return Promise.resolve(null)
    const from = (queue ??= { accountId, presses: 0, sending: Promise.resolve() })
    pressedStartPage.value = page
    const press = ++from.presses
    const answer = from.sending.then(() => sendStartPage(page, press, from))
    from.sending = answer
    return answer
  }

  async function signOut(): Promise<SignInFailure | null> {
    try {
      await endSession()
    } catch (error) {
      if (!(error instanceof ApiProblem && error.status === 401)) return toFailure(error)
    }
    dropQuestion()
    const cleared = leave()
    choseToLeave.value = true
    await cleared
    return null
  }

  return {
    status,
    account,
    isInstanceAdmin,
    choseToLeave,
    mayWorkOffline,
    startPage,
    chooseStartPage,
    load,
    reload,
    register,
    registerWithPassword,
    signIn,
    signInWithPassword,
    signOut,
  }
})
