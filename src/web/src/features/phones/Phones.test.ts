import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PhoneDetail } from '@/api'
import { findAsk, findPanel, openPanel } from '@/test/accountPage'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { clickElement, readText } from '@/test/queries'
import { household } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const sam = '7d6b0b1e-0000-4000-8000-0000000000c1'
const tablet = '7d6b0b1e-0000-4000-8000-0000000000c2'

type Answer = (request: Request) => Response | Promise<Response>

let phones: PhoneDetail[]
let sent: string[]
let browser: ReturnType<typeof stubPasskeyBrowser>
let mounted: { unmount: () => void } | null = null

const answerSignOut = (id: string): Answer => () => {
  sent.push(`DELETE ${id}`)
  phones = phones.filter((phone) => phone.id !== id)
  return new Response(null, { status: 204 })
}

async function open(extra: Record<string, Answer> = {}) {
  const app = await mountRoutedApp(
    '/account',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/households': () => Response.json([household]),
      'GET /api/oauth/connections': () => Response.json([]),
      [`GET /api/households/${household.id}/access-tokens`]: () => Response.json([]),
      'GET /api/phones': () => Response.json(phones),
      [`DELETE /api/phones/${sam}`]: answerSignOut(sam),
      [`DELETE /api/phones/${tablet}`]: answerSignOut(tablet),
      ...extra,
    },
    true,
  )
  mounted = app
  await app.settle()
  return app
}

const findRow = (app: { root: HTMLElement }) => app.root.querySelector<HTMLElement>('[data-account-row="phones"]')
const readRowValue = (app: { root: HTMLElement }) => readText(findRow(app)!.querySelector('[data-row-value]'))
const findAllPhones = () => [...findPanel()!.querySelectorAll<HTMLElement>('[data-phone]')]
const readCell = (row: Element, name: string) => readText(row.querySelector(`[data-phone-${name}]`))
const findInDialog = (name: string) => findAsk()!.querySelector<HTMLButtonElement>(`[data-phone-${name}]`)!
const readAnnouncements = () => [...document.body.querySelectorAll('[data-phones-announcement]')].map(readText).join('')

async function openPhones(app: Awaited<ReturnType<typeof open>>) {
  await vi.waitFor(() => expect(findRow(app)).not.toBeNull())
  await openPanel(app, 'phones')
}

async function askToSignOut(at = 0) {
  clickElement(findAllPhones()[at]!.querySelector('[data-phone-sign-out]'))
  await vi.waitFor(() => expect(findAsk()).not.toBeNull())
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 30, 10, 0))
  phones = [
    { id: sam, name: 'Sam’s phone', signedInAt: new Date(2026, 0, 3, 9).toISOString(), lastUsedAt: new Date(2026, 11, 30, 8).toISOString() },
    { id: tablet, name: '<b>Kitchen</b> tablet', signedInAt: new Date(2025, 10, 20, 9).toISOString(), lastUsedAt: new Date(2026, 11, 29, 8).toISOString() },
  ]
  sent = []
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})

afterEach(() => {
  mounted?.unmount()
  mounted = null
  browser.restore()
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('the phones, on the account page', () => {
  it('has no row when no phone is signed in', async () => {
    phones = []
    const app = await open()

    expect(app.requests.some((request) => new URL(request.url).pathname === '/api/phones')).toBe(true)
    expect(findRow(app)).toBeNull()
  })

  it('names the one phone on the row, and counts more', async () => {
    const two = await open()
    await vi.waitFor(() => expect(findRow(two)).not.toBeNull())
    expect(readRowValue(two)).toBe('2 phones')
    two.unmount()
    document.body.innerHTML = ''

    phones = phones.slice(0, 1)
    const one = await open()
    await vi.waitFor(() => expect(findRow(one)).not.toBeNull())
    expect(readRowValue(one)).toBe('Sam’s phone')
  })

  it('lists each phone by its name as text, with when it signed in and was last used, and a Sign out named for it', async () => {
    await openPhones(await open())

    expect(findAllPhones().map((row) => readCell(row, 'name'))).toEqual(['Sam’s phone', '<b>Kitchen</b> tablet'])
    expect(findAllPhones().map((row) => readCell(row, 'times'))).toEqual(['Signed in 3 January, last used today', 'Signed in 20 November 2025, last used yesterday'])
    expect(findAllPhones()[0]!.querySelector('[data-phone-sign-out]')!.getAttribute('aria-label')).toBe('Sign out Sam’s phone, signed in 3 January')
    expect(findPanel()!.querySelector('b')).toBeNull()
  })

  it('asks before signing a phone out, then drops it and says so', async () => {
    const app = await open()
    await openPhones(app)

    await askToSignOut()
    expect(readText(findAsk())).toContain('Sign out this phone?')
    expect(readText(findAsk()!.querySelector('[data-phone-sign-out-confirm]'))).toBe('Sam’s phone, signed in 3 January, has to sign in again.')
    expect(sent).toEqual([])
    clickElement(findInDialog('sign-out-yes'))

    await vi.waitFor(() => expect(findAllPhones()).toHaveLength(1))
    expect(sent).toEqual([`DELETE ${sam}`])
    expect(readRowValue(app)).toBe('<b>Kitchen</b> tablet')
    expect(readAnnouncements()).toBe('Sam’s phone is signed out.')
    await vi.waitFor(() => expect(document.activeElement).toBe(findAllPhones()[0]!.querySelector('[data-phone-sign-out]')))
  })

  it('signs nothing out when the question is cancelled', async () => {
    await openPhones(await open())

    await askToSignOut()
    clickElement(findInDialog('sign-out-cancel'))

    await vi.waitFor(() => expect(findAsk()).toBeNull())
    expect(sent).toEqual([])
    expect(findAllPhones()).toHaveLength(2)
  })

  it.each([
    ['for a quick re-read', false],
    ['for a re-read that fails', true],
  ])('closes the panel and drops the row once the last phone is signed out, and still says so, %s', async (_, fails) => {
    phones = phones.slice(0, 1)
    const app = await open({
      'GET /api/phones': () => (fails && sent.length > 0 ? new Response(null, { status: 500 }) : Response.json(phones)),
    })
    await openPhones(app)

    await askToSignOut()
    clickElement(findInDialog('sign-out-yes'))

    await vi.waitFor(() => expect(findPanel()).toBeNull())
    expect(findRow(app)).toBeNull()
    expect(readAnnouncements()).toBe('Sam’s phone is signed out.')
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('[data-account-opens="add"]')))
  })

  it('tells apart two phones with one name signed in on one day by the time, everywhere it says when', async () => {
    const one = phones[0]!
    phones = [
      { ...one, signedInAt: new Date(2026, 11, 30, 14, 5).toISOString() },
      { ...one, id: tablet, signedInAt: new Date(2026, 11, 30, 9, 40).toISOString() },
      { ...one, id: `${tablet}-older`, signedInAt: new Date(2026, 0, 3, 9).toISOString() },
    ]
    await openPhones(await open())

    expect(findAllPhones().map((row) => readCell(row, 'times'))).toEqual([
      'Signed in 30 December at 14:05, last used today',
      'Signed in 30 December at 09:40, last used today',
      'Signed in 3 January, last used today',
    ])
    expect(findAllPhones()[0]!.querySelector('[data-phone-sign-out]')!.getAttribute('aria-label')).toBe('Sign out Sam’s phone, signed in 30 December at 14:05')
    await askToSignOut()
    expect(readText(findAsk()!.querySelector('[data-phone-sign-out-confirm]'))).toBe('Sam’s phone, signed in 30 December at 14:05, has to sign in again.')
  })

  it('drops a phone that was already signed out elsewhere', async () => {
    await openPhones(
      await open({
        [`DELETE /api/phones/${sam}`]: () => {
          phones = phones.slice(1)
          return makeProblemResponse(404, 'no-such-phone', 'You have no phone signed in with that id.')
        },
      }),
    )

    await askToSignOut()
    clickElement(findInDialog('sign-out-yes'))

    await vi.waitFor(() => expect(findAllPhones()).toHaveLength(1))
    expect(readAnnouncements()).toBe('')
  })

  it('says on the row that the phones could not be read, and the panel reads them again', async () => {
    let failing = true
    const app = await open({
      'GET /api/phones': () => (failing ? new Response(null, { status: 500 }) : Response.json(phones)),
    })
    await openPhones(app)
    expect(readRowValue(app)).toBe('Could not load')

    failing = false
    clickElement(findPanel()!.querySelector('[data-phones-retry]'))

    await vi.waitFor(() => expect(findAllPhones()).toHaveLength(2))
    expect(readRowValue(app)).toBe('2 phones')
  })

  it('never shows a signed-out phone when reading the phones again fails', async () => {
    let signedOut = false
    const app = await open({
      'GET /api/phones': () => (signedOut ? new Response(null, { status: 500 }) : Response.json(phones)),
      [`DELETE /api/phones/${sam}`]: () => {
        signedOut = true
        return new Response(null, { status: 204 })
      },
    })
    await openPhones(app)

    await askToSignOut()
    clickElement(findInDialog('sign-out-yes'))

    await vi.waitFor(() => expect(readAnnouncements()).toBe('Sam’s phone is signed out.'))
    expect(findAllPhones().map((row) => readCell(row, 'name'))).toEqual(['<b>Kitchen</b> tablet'])
    expect(readRowValue(app)).toBe('<b>Kitchen</b> tablet')
  })

  it('cannot sign out without a connection, and says why', async () => {
    const app = await open()
    await openPhones(app)

    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    window.dispatchEvent(new Event('offline'))
    await app.settle()

    expect(findAllPhones()[0]!.querySelector<HTMLButtonElement>('[data-phone-sign-out]')!.disabled).toBe(true)
    expect(readText(findPanel()!.querySelector('[data-phones-offline]'))).toBe('Phones need a connection.')
  })
})
