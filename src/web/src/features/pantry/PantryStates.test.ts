import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useLiveStore } from '@/features/live/useLiveStore'
import { makeProblemResponse } from '@/test/authFakes'
import { chooseFromMenu, closeMenu, findEntryNamed, openMenu, readMenuEntries } from '@/test/menus'
import {
  choice,
  clickInToast,
  countSent,
  fake,
  holdFirstStateChange,
  leavePantry,
  listPath,
  makeCupboard,
  makeFreezer,
  makePeas,
  menuButton,
  openItem,
  openReady,
  pantryPath,
  putOnList,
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
  it('has the three states with the current one ticked, then shopping, then move and copy', async () => {
    fake.pantry.locations[0]!.stock = [makePeas('Low')]
    const app = await openReady()

    const entries = await readMenuEntries(menuButton(app, 'peas'))

    expect(entries.map((entry) => [readText(entry), entry.getAttribute('aria-checked')])).toEqual([
      ['Have', 'false'],
      ['Low', 'true'],
      ['Out', 'false'],
      ['Add to shopping list', null],
      ['Move to…', null],
      ['Copy to…', null],
    ])
  })

  it.each(['Add to shopping list', 'Move to…'])('has a line above "%s"', async (name) => {
    const app = await openReady()

    await openMenu(menuButton(app, 'peas'))

    const inOrder = [...document.body.querySelectorAll('[role="menu"] :is([role="separator"], [role^="menuitem"])')]
    expect(inOrder[inOrder.indexOf(findEntryNamed(name)!) - 1]!.getAttribute('role')).toBe('separator')
  })

  it('has no move or copy when there is one location', async () => {
    fake.pantry = { locations: [makeFreezer([makePeas()])], version: 3 }
    const app = await openReady()

    const entries = await readMenuEntries(menuButton(app, 'peas'))

    expect(entries.map((entry) => readText(entry))).toEqual(['Have', 'Low', 'Out', 'Add to shopping list'])
  })

  it('sends nothing when the ticked state is chosen', async () => {
    const app = await openReady()

    await choose(app, 'Have')
    await new Promise((done) => setTimeout(done, 50))

    expect(countChanges(app)).toBe(0)
    expect(readToasts()).toEqual([])
  })
})

describe('adding to the shopping list from the menu', () => {
  const findShoppingEntry = () => document.body.querySelector<HTMLElement>('[role="menu"] [data-pantry-menu-shopping]')
  const isOff = (entry: HTMLElement | null) => entry?.getAttribute('aria-disabled') === 'true'

  /** Chooses it once the list has been read, before which it is off. */
  async function addPeas(app: App) {
    await openMenu(menuButton(app, 'peas'))
    await vi.waitFor(() => expect(isOff(findShoppingEntry())).toBe(false))
    await closeMenu()
    await choose(app, 'Add to shopping list')
  }

  it('adds the item once, says so, and then says it is on the list', async () => {
    const app = await openReady()

    await addPeas(app)

    await expectToast('Added peas to the shopping list.')
    expect(fake.sent.added).toEqual(['Peas'])
    await openMenu(menuButton(app, 'peas'))
    expect(readText(findShoppingEntry())).toBe('On your shopping list')
    expect(isOff(findShoppingEntry())).toBe(true)
  })

  it('is off when the list could not be read', async () => {
    const app = await openReady({ [`GET ${listPath}`]: failure })

    await openMenu(menuButton(app, 'peas'))

    expect(readText(findShoppingEntry())).toBe('Add to shopping list')
    expect(isOff(findShoppingEntry())).toBe(true)
  })

  it('says it is on the list when the answer was lost and the add waits to be sent', async () => {
    const app = await openReady({ [`POST ${listPath}/items`]: failure })

    await addPeas(app)

    await expectToast('Added peas to the shopping list.')
    await openMenu(menuButton(app, 'peas'))
    expect(readText(findShoppingEntry())).toBe('On your shopping list')
  })

  it('is off for another item while an add is on its way', async () => {
    fake.pantry.locations[0]!.stock.push({ id: sid(2), foodId: 'flour', name: 'Flour', state: 'Have' })
    let release!: () => void
    const gate = new Promise<void>((resolve) => (release = resolve))
    const app = await openReady({
      [`POST ${listPath}/items`]: async () => {
        await gate
        putOnList({ text: 'Peas', foodId: 'peas' })
        return Response.json({ ...fake.list, version: 2 })
      },
    })
    await addPeas(app)
    await vi.waitFor(() => expect(countSent(app, 'POST', listPath)).toBe(1))

    await openMenu(menuButton(app, 'flour'))
    expect(isOff(findShoppingEntry())).toBe(true)

    release()
    await vi.waitFor(() => expect(isOff(findShoppingEntry())).toBe(false))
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
    let answerRead!: () => void
    const readGate = new Promise<void>((resolve) => (answerRead = resolve))
    let readsAsked = 0
    const app = await openReady({
      ...routes,
      [`GET ${pantryPath}`]: async () => {
        if (readsAsked++ > 0) await readGate
        return Response.json(fake.pantry)
      },
    })
    useLiveStore().connect(() => Promise.resolve(householdId))
    await vi.waitFor(() => expect(useLiveStore().live).toBe(true))
    await vi.waitFor(() => expect(readsAsked).toBeGreaterThan(1))
    await choose(app, 'Low')
    fake.pantry = { locations: [makeFreezer([makePeas(), { id: sid(2), foodId: 'flour', name: 'Flour', state: 'Have' }]), makeCupboard()], version: 9 }

    answerRead()

    await vi.waitFor(() => expect(row(app, 'flour')).not.toBeNull())
    expect(state(app)).toBe('Low')
    release()
    await expectToast('Peas: Low.')
  })

  it('undoes to what was saved, not to a state that was then refused', async () => {
    fake.pantry.locations[0]!.stock = [{ ...makePeas(), useBy: '2030-01-01' }]
    const { release, routes } = holdFirstStateChange({ refuse: true })
    const app = await openReady(routes)
    await choose(app, 'Out')
    await choose(app, 'Low')

    release()
    await vi.waitFor(() => expect(readToasts()).toContainEqual('Peas: Low.'))
    clickInToast('Undo')

    await vi.waitFor(() => expect(fake.sent.stocks).toEqual({ entries: [{ stockId: sid(1), state: 'Have', amount: null, useBy: '2030-01-01' }] }))
  })

  it('sends the last choice when the answer to the one before it was lost', async () => {
    const { release, routes } = holdFirstStateChange({ refuse: true })
    const app = await openReady(routes)
    await choose(app, 'Low')
    await choose(app, 'Have')

    release()

    await vi.waitFor(() => expect(countChanges(app)).toBe(2))
    expect(fake.sent.state).toEqual({ state: 'Have' })
    await vi.waitFor(() => expect(state(app)).toBe('Have'))
  })

  it('undoes the second of two choices to the first', async () => {
    const { release, routes } = holdFirstStateChange()
    const app = await openReady(routes)
    await choose(app, 'Low')
    await choose(app, 'Out')

    release()
    await expectToast('Peas: Out.')
    clickInToast('Undo')

    await vi.waitFor(() => expect(fake.sent.stocks).toEqual({ entries: [{ stockId: sid(1), state: 'Low', amount: null, useBy: null }] }))
  })

  it('gives up on an answer that does not come', async () => {
    const timeout = vi.spyOn(AbortSignal, 'timeout')
    const app = await openReady()
    timeout.mockClear()

    await choose(app, 'Low')

    await expectToast('Peas: Low.')
    expect(timeout).toHaveBeenCalledWith(20_000)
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
