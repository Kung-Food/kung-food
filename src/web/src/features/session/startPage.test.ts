import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { useSessionStore } from './useSessionStore'

type Answers = Parameters<typeof mountRoutedApp>[1]

let browser: ReturnType<typeof stubPasskeyBrowser>
const mounted: { unmount: () => void; stop: () => void }[] = []

/** Mounts the app at an address, with the answers given. */
async function open(path: string, answers: Answers = {}) {
  const app = await mountRoutedApp(path, answers)
  mounted.push(app)
  return app
}

/** The answers for someone signed in whose account starts on the page. */
const signedInOn = (startPage: string): Answers => ({ 'GET /api/auth/me': () => Response.json({ ...cook, startPage }) })

const passkeySignIn = (startPage: string): Answers => ({
  'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
  'POST /api/auth/sign-in/finish': () => Response.json({ ...cook, startPage }),
})

/** Unmounts what is open, as closing the app does. */
function closeApp() {
  mounted.splice(0).forEach((app) => (app.stop(), app.unmount()))
}

beforeEach(() => {
  localStorage.clear()
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  closeApp()
  browser.restore()
})

const pages = [
  ['Tonight', '/tonight'],
  ['Recipes', '/recipes'],
  ['Shopping', '/shopping'],
] as const

describe('the page the app opens on', () => {
  it.each(pages)('opens %s from the main address', async (startPage, path) => {
    const app = await open('/', signedInOn(startPage))
    expect(app.where().fullPath).toBe(path)
  })

  it('is Tonight for a value this version does not know', async () => {
    const app = await open('/', signedInOn('Pantry'))
    expect(app.where().fullPath).toBe('/tonight')
  })

  it('keeps the query and hash, and leaves no step behind for Back', async () => {
    const app = await open('/pantry', signedInOn('Shopping'))

    await app.router.push('/?from=icon#top')
    expect(app.where().fullPath).toBe('/shopping?from=icon#top')

    app.router.back()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/pantry'))
  })

  it('shows the chosen page after signing in with no page asked for', async () => {
    const app = await open('/', passkeySignIn('Recipes'))
    expect(app.where().fullPath).toBe('/sign-in')

    app.button('Sign in with a passkey').click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
  })

  it('shows a page that was asked for, signed in or after signing in', async () => {
    const signedIn = await open('/pantry', signedInOn('Shopping'))
    expect(signedIn.where().fullPath).toBe('/pantry')
    closeApp()
    localStorage.clear()

    const app = await open('/pantry', passkeySignIn('Shopping'))
    app.button('Sign in with a passkey').click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/pantry'))
  })

  it('stays on Tonight when Tonight is opened by its own address', async () => {
    const app = await open('/tonight', signedInOn('Recipes'))
    expect(app.where().fullPath).toBe('/tonight')
    expect(app.where().name).toBe('tonight')
  })

  it('opens from the copy kept on the device with no connection', async () => {
    await open('/', signedInOn('Shopping'))
    closeApp()

    const app = await open('/', { 'GET /api/auth/me': () => Response.error() })

    expect(app.where().fullPath).toBe('/shopping')
  })

  it('is Tonight with no connection when the kept copy names no page', async () => {
    localStorage.setItem('kf-signed-in', '1')
    localStorage.setItem('kf-start-page', 'Pantry')

    const app = await open('/', { 'GET /api/auth/me': () => Response.error() })

    expect(app.where().fullPath).toBe('/tonight')
  })

  it('forgets the kept copy on signing out', async () => {
    await open('/', { ...signedInOn('Shopping'), 'POST /api/auth/sign-out': () => new Response(null, { status: 204 }) })
    expect(localStorage.getItem('kf-start-page')).toBe('Shopping')

    await useSessionStore().signOut()

    expect(localStorage.getItem('kf-start-page')).toBeNull()
  })

  it('forgets the kept copy when the server says the session has ended', async () => {
    await open('/', signedInOn('Shopping'))
    closeApp()

    await open('/', { 'GET /api/auth/me': () => makeProblemResponse(401, 'unauthorised', 'Sign in.') })

    expect(localStorage.getItem('kf-start-page')).toBeNull()
  })
})
