import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useLiveStore } from '@/features/live/useLiveStore'
import { makeProblemResponse } from '@/test/authFakes'
import { hubs } from '@/test/liveHubFake'
import { chooseFromMenu, readMenuEntries } from '@/test/menus'
import {
  bump,
  choice,
  clickInToast,
  countSent,
  fake,
  leavePantry,
  makeCupboard,
  makeFreezer,
  makePeas,
  menuButton,
  openItem,
  openReady,
  pantryPath,
  reads,
  resetPantry,
  row,
  sid,
  stockOf,
  type App,
} from '@/test/pantryPage'
import { readText } from '@/test/queries'
import { householdId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))

const statePath = `${pantryPath}/stock/${sid(1)}/state`
const amount = { quantity: { numerator: '1', denominator: '2' }, unit: 'kg' }
const state = (app: App) => row(app, 'peas')!.getAttribute('data-state')
const tag = (app: App, food = 'peas') => readText(row(app, food)!.querySelector('[data-pantry-state-tag]'))
const countChanges = (app: App) => countSent(app, 'PUT', '/state')
const choose = (app: App, name: string) => chooseFromMenu(menuButton(app, 'peas'), name)
const failure = () => makeProblemResponse(500, 'internal', 'Something went wrong. Try again.')

/** An answer to a state change that waits until it is let go. */
function holdFirstStateChange() {
  let release!: () => void
  const gate = new Promise<void>((resolve) => (release = resolve))
  let held = false
  const answer = async (request: Request) => {
    const body = (await request.json()) as { state: 'Have' | 'Low' | 'Out' }
    fake.sent.state = body
    if (!held) {
      held = true
      await gate
    }
    stockOf(sid(1)).state = body.state
    return bump()
  }
  return { release, routes: { [`PUT ${statePath}`]: answer } }
}

beforeEach(resetPantry)
afterEach(leavePantry)

describe('a row', () => {
  it('has the name and a button for its menu, and no state words for an item that is have', async () => {
    const app = await openReady()

    expect(readText(row(app, 'peas'))).toBe('Peas')
    expect(row(app, 'peas')!.querySelector('[data-pantry-state-tag]')).toBeNull()
    expect(menuButton(app, 'peas').getAttribute('aria-label')).toBe('More for Peas')
  })

  it.each(['Low', 'Out'] as const)('tags an item that is %s, inside the button that opens it', async (held) => {
    fake.pantry.locations[0]!.stock = [makePeas(held)]
    const app = await openReady()

    expect(tag(app)).toBe(held)
    expect(readText(row(app, 'peas')!.querySelector('[data-pantry-open]'))).toBe(`Peas, ${held}`)
  })

  it('has its menu off without a connection', async () => {
    const app = await openReady()

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(menuButton(app, 'peas').disabled).toBe(true))
  })
})

describe('the menu of a row', () => {
  it('has the three states with the current one ticked, then move and copy', async () => {
    fake.pantry.locations[0]!.stock = [makePeas('Low')]
    const app = await openReady()

    const entries = await readMenuEntries(menuButton(app, 'peas'))

    expect(entries.map((entry) => [readText(entry), entry.getAttribute('aria-checked')])).toEqual([
      ['Have', 'false'],
      ['Low', 'true'],
      ['Out', 'false'],
      ['Move to…', null],
      ['Copy to…', null],
    ])
  })

  it('has the three states only when there is one location', async () => {
    fake.pantry = { locations: [makeFreezer([makePeas()])], version: 3 }
    const app = await openReady()

    const entries = await readMenuEntries(menuButton(app, 'peas'))

    expect(entries.map((entry) => readText(entry))).toEqual(['Have', 'Low', 'Out'])
  })

  it('sends nothing when the ticked state is chosen', async () => {
    const app = await openReady()

    await choose(app, 'Have')
    await new Promise((done) => setTimeout(done, 50))

    expect(countChanges(app)).toBe(0)
    expect(readToasts()).toEqual([])
  })
})

describe('choosing a state', () => {
  it('sends one change, shows it and says it', async () => {
    const app = await openReady()

    await choose(app, 'Low')

    await expectToast('Peas: Low.')
    expect(fake.sent.state).toEqual({ state: 'Low' })
    expect(countChanges(app)).toBe(1)
    expect(state(app)).toBe('Low')
    expect(tag(app)).toBe('Low')
  })

  it('shows the state before the server answers, and sends changes to one item in order', async () => {
    const { release, routes } = holdFirstStateChange()
    const app = await openReady(routes)

    await choose(app, 'Low')
    await vi.waitFor(() => expect(state(app)).toBe('Low'))
    await choose(app, 'Out')

    expect(state(app)).toBe('Out')
    expect(countChanges(app)).toBe(1)
    release()
    await vi.waitFor(() => expect(countChanges(app)).toBe(2))
    await vi.waitFor(() => expect(stockOf(sid(1)).state).toBe('Out'))
    await expectToast('Peas: Out.')
    expect(state(app)).toBe('Out')
  })

  it('puts back the state, the amount and the use-by date from before on Undo', async () => {
    fake.pantry.locations[0]!.stock = [{ ...makePeas('Low'), amount, useBy: '2030-01-01' }]
    const app = await openReady()

    await choose(app, 'Out')
    await expectToast('Peas: Out.')
    clickInToast('Undo')

    await vi.waitFor(() => expect(fake.sent.stocks).toEqual({ entries: [{ stockId: sid(1), state: 'Low', amount, useBy: '2030-01-01' }] }))
    await vi.waitFor(() => expect(state(app)).toBe('Low'))
  })

  it('says why the Undo was refused', async () => {
    const app = await openReady({ [`PUT ${pantryPath}/stock`]: failure })

    await choose(app, 'Low')
    await expectToast('Peas: Low.')
    clickInToast('Undo')

    await expectToast('Something went wrong.')
  })

  it('goes back to what it was, and says why, when the change is refused', async () => {
    const app = await openReady({ [`PUT ${statePath}`]: failure })

    await choose(app, 'Out')

    await expectToast('Something went wrong.')
    await vi.waitFor(() => expect(state(app)).toBe('Have'))
  })

  it('keeps the chosen state while a change from another device is read', async () => {
    const { release, routes } = holdFirstStateChange()
    const app = await openReady(routes)
    useLiveStore().connect(() => Promise.resolve(householdId))
    await vi.waitFor(() => expect(useLiveStore().live).toBe(true))
    await new Promise((done) => setTimeout(done, 50))
    await choose(app, 'Low')
    const before = reads(app)
    fake.pantry = { locations: [makeFreezer([makePeas()]), makeCupboard()], version: 9 }

    hubs[0]!.emit({ entity: 'pantry', version: 9 })
    await new Promise((done) => setTimeout(done, 50))

    expect(state(app)).toBe('Low')
    release()
    await vi.waitFor(() => expect(reads(app)).toBeGreaterThanOrEqual(before))
  })

  it('in the panel sends it at once, with the same toast', async () => {
    const app = await openReady()
    await openItem(app, 'peas')

    choice('state', 'Out').click()

    await vi.waitFor(() => expect(fake.sent.state).toEqual({ state: 'Out' }))
    await expectToast('Peas: Out.')
    expect(state(app)).toBe('Out')
  })
})
