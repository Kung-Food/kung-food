import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useLiveStore } from '@/features/live/useLiveStore'
import { makeProblemResponse } from '@/test/authFakes'
import { hubs } from '@/test/liveHubFake'
import { chooseFromMenu } from '@/test/menus'
import {
  bump,
  choice,
  clickInToast,
  countSent,
  fake,
  foodField,
  holdFirstStateChange,
  leavePantry,
  lid,
  location,
  makeCupboard,
  makeFreezer,
  makePeas,
  nameButton,
  stockOf,
  openItem,
  openReady,
  pantryPath,
  resetPantry,
  rowOfStock,
  sid,
  type App,
} from '@/test/pantryPage'
import { findDialog, readText } from '@/test/queries'
import { householdId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))

const amount = { quantity: { numerator: '1', denominator: '2' }, unit: 'kg' }
const peas = () => ({ ...makePeas('Low'), amount, useBy: '2030-01-01' })
const held = (locationId: string) => location(locationId).stock
const menuOf = (app: App, stockId: string) => rowOfStock(app, stockId).querySelector<HTMLButtonElement>('[data-pantry-menu]')!
const places = () => [...(findDialog()?.querySelectorAll<HTMLButtonElement>('[data-pantry-place]') ?? [])]
const readPlaces = () => [...document.querySelectorAll('[data-pantry-place]')].map((button) => readText(button))
const place = (id: string) => findDialog()!.querySelector<HTMLButtonElement>(`[data-pantry-place="${id}"]`)!
const cancel = () => findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-place-cancel]')!
const title = () => readText(findDialog()?.querySelector('h2'))

async function openPlaces(app: App, action: 'Move to…' | 'Copy to…', stockId = sid(1)) {
  await chooseFromMenu(menuOf(app, stockId), action)
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}

/** Waits for the dialog to go and focus to land on the menu button of the item, wherever it now is. */
async function expectFocusOnMenuOf(app: App, stockId: string, locationId: string) {
  await vi.waitFor(() => expect(findDialog()).toBeNull())
  await vi.waitFor(() => expect(document.activeElement).toBe(menuOf(app, stockId)))
  expect(menuOf(app, stockId).closest('[data-pantry-location]')!.getAttribute('data-location-id')).toBe(locationId)
}

const goOffline = () => {
  vi.stubGlobal('navigator', { ...navigator, onLine: false })
  window.dispatchEvent(new Event('offline'))
}
const pressEscape = () => findDialog()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))

/** Makes a closing dialog seem to animate, so that it stays drawn as it does while it fades. */
function keepClosingDialogDrawn() {
  const read = window.getComputedStyle.bind(window)
  vi.spyOn(window, 'getComputedStyle').mockImplementation((element, pseudo) => {
    const style = read(element, pseudo)
    return new Proxy(style, {
      get(target, key) {
        if (key === 'animationName' && element.getAttribute('role') === 'dialog') return element.getAttribute('data-state') === 'closed' ? 'leave' : 'enter'
        const value = Reflect.get(target, key) as unknown
        return typeof value === 'function' ? value.bind(target) : value
      },
    })
  })
}

async function connectLive() {
  useLiveStore().connect(() => Promise.resolve(householdId))
  await vi.waitFor(() => expect(useLiveStore().live).toBe(true))
}

beforeEach(async () => {
  await resetPantry()
  fake.pantry = { locations: [makeFreezer([peas()]), makeCupboard()], version: 3 }
})
afterEach(leavePantry)

describe('the dialog for where an item goes', () => {
  it('names the item and has a button for each other location, in the household’s order', async () => {
    fake.pantry.locations.push({ id: lid(3), name: 'Shelf', stock: [{ ...makePeas(), id: sid(3) }] })
    const app = await openReady()

    await openPlaces(app, 'Move to…')

    expect(title()).toBe('Move Peas to')
    expect(places().map((button) => [readText(button), button.disabled])).toEqual([
      ['Cupboard', false],
      ['Shelf, Already there', true],
    ])
    expect(readText(cancel())).toBe('Cancel')
  })

  it('closes on Cancel, sending nothing, with focus back on the item’s menu button', async () => {
    const app = await openReady()
    await openPlaces(app, 'Copy to…')
    expect(title()).toBe('Copy Peas to')

    cancel().click()

    await expectFocusOnMenuOf(app, sid(1), lid(1))
    expect(countSent(app, 'POST', '/copies')).toBe(0)
  })

  it('has its buttons off while the change is on its way', async () => {
    let accept!: () => void
    const gate = new Promise<void>((resolve) => (accept = resolve))
    const app = await openReady({
      [`PUT ${pantryPath}/stock/${sid(1)}/location`]: async () => {
        await gate
        return bump()
      },
    })
    await openPlaces(app, 'Move to…')

    place(lid(2)).click()

    await vi.waitFor(() => expect(place(lid(2)).disabled).toBe(true))
    expect(cancel().disabled).toBe(true)
    accept()
    await vi.waitFor(() => expect(findDialog()).toBeNull())
  })

  it('keeps its list, and sends nothing more, while it fades away', async () => {
    fake.pantry.locations.push({ id: lid(3), name: 'Shelf', stock: [] })
    const app = await openReady()
    await openPlaces(app, 'Move to…')
    keepClosingDialogDrawn()

    place(lid(2)).click()
    await expectToast('Moved Peas to Cupboard.')

    expect(places().map((button) => [readText(button), button.disabled])).toEqual([
      ['Cupboard', true],
      ['Shelf', true],
    ])
    place(lid(2)).click()
    await new Promise((done) => setTimeout(done, 50))
    expect(countSent(app, 'PUT', '/location')).toBe(1)
  })

  it('stays open on Escape while the change is on its way', async () => {
    let accept!: () => void
    const gate = new Promise<void>((resolve) => (accept = resolve))
    const app = await openReady({
      [`PUT ${pantryPath}/stock/${sid(1)}/location`]: async () => {
        await gate
        return bump()
      },
    })
    await openPlaces(app, 'Move to…')
    place(lid(2)).click()
    await vi.waitFor(() => expect(place(lid(2)).disabled).toBe(true))

    pressEscape()
    await new Promise((done) => setTimeout(done, 50))

    expect(findDialog()).not.toBeNull()
    accept()
    await vi.waitFor(() => expect(findDialog()).toBeNull())
  })

  it('says it needs a connection, with the locations off and Cancel on', async () => {
    const app = await openReady()
    await openPlaces(app, 'Move to…')

    goOffline()

    await vi.waitFor(() => expect(place(lid(2)).disabled).toBe(true))
    expect(readText(findDialog()!.querySelector('[data-pantry-place-offline]'))).toBe('The pantry needs a connection.')
    expect(cancel().disabled).toBe(false)
  })

  it('gives focus to the item’s name when its menu button is off', async () => {
    const app = await openReady()
    await openPlaces(app, 'Move to…')
    goOffline()
    await vi.waitFor(() => expect(place(lid(2)).disabled).toBe(true))

    await vi.waitFor(() => expect(findDialog()!.querySelector('.pointer-events-none')).toBeNull())
    pressEscape()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(nameButton(app, 'peas')))
  })

  it('gives focus to where items are added when the item has gone', async () => {
    const app = await openReady()
    await connectLive()
    await openPlaces(app, 'Move to…')
    fake.pantry = { locations: [makeFreezer(), makeCupboard()], version: 9 }

    hubs[0]!.emit({ entity: 'pantry', version: 9 })

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(foodField(app)))
  })

  it('takes no press on a location in its first moment, when Cancel has focus', async () => {
    const app = await openReady()
    await openPlaces(app, 'Move to…')
    const list = findDialog()!.querySelector('[data-pantry-place-dialog]')!

    expect(list.classList).toContain('pointer-events-none')
    await vi.waitFor(() => expect(document.activeElement).toBe(cancel()))
    await vi.waitFor(() => expect(list.classList).not.toContain('pointer-events-none'))
  })

  it('stays open, with its own item’s locations, when a move from the panel ends', async () => {
    fake.pantry.locations[1]!.stock = [{ id: sid(2), foodId: 'flour', name: 'Flour', state: 'Have' }]
    fake.pantry.locations.push({ id: lid(3), name: 'Shelf', stock: [] })
    let accept!: () => void
    const gate = new Promise<void>((resolve) => (accept = resolve))
    const app = await openReady({
      [`PUT ${pantryPath}/stock/${sid(1)}/location`]: async () => {
        await gate
        return bump()
      },
    })
    await openPlaces(app, 'Move to…')
    cancel().click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await openItem(app, 'peas')
    choice('places', 'Shelf').click()
    await vi.waitFor(() => expect(countSent(app, 'PUT', '/location')).toBe(1))
    await chooseFromMenu(menuOf(app, sid(2)), 'Move to…')
    await vi.waitFor(() => expect(readPlaces()).toEqual(['Freezer', 'Shelf']))
    // Its buttons are all off, so focus is on the dialog itself and not on the page behind it.
    await vi.waitFor(() => expect(document.activeElement?.contains(document.querySelector('[data-pantry-place-dialog]'))).toBe(true))
    expect(document.activeElement).not.toBe(document.body)

    accept()

    await expectToast('Moved Peas to Shelf.')
    await new Promise((done) => setTimeout(done, 50))
    expect(readPlaces()).toEqual(['Freezer', 'Shelf'])
  })

  it('closes when the last other location is removed on another device', async () => {
    const app = await openReady()
    await connectLive()
    await openPlaces(app, 'Move to…')
    fake.pantry = { locations: [makeFreezer([peas()])], version: 9 }

    hubs[0]!.emit({ entity: 'pantry', version: 9 })

    await vi.waitFor(() => expect(findDialog()).toBeNull())
  })
})

describe('moving an item', () => {
  it('takes it there with its state, amount and date, says so, and Undo puts it back', async () => {
    const app = await openReady()
    await openPlaces(app, 'Move to…')

    place(lid(2)).click()

    await expectFocusOnMenuOf(app, sid(1), lid(2))
    expect(held(lid(1))).toEqual([])
    expect(held(lid(2))).toEqual([peas()])
    await expectToast('Moved Peas to Cupboard.')
    clickInToast('Undo')
    await vi.waitFor(() => expect(held(lid(1))).toEqual([peas()]))
    expect(held(lid(2))).toEqual([])
  })

  it('undoes to where the item was when its turn came, after an Undo still on its way', async () => {
    fake.pantry.locations.push({ id: lid(3), name: 'Shelf', stock: [] })
    let answer!: () => void
    const gate = new Promise<void>((resolve) => (answer = resolve))
    const asked: string[] = []
    const app = await openReady({
      [`PUT ${pantryPath}/stock/${sid(1)}/location`]: async (request) => {
        const { locationId } = (await request.json()) as { locationId: string }
        asked.push(locationId)
        if (asked.length === 2) await gate
        const stock = stockOf(sid(1))
        fake.pantry.locations.forEach((l) => (l.stock = l.stock.filter((s) => s.id !== sid(1))))
        location(locationId).stock.push(stock)
        return bump()
      },
    })
    await openPlaces(app, 'Move to…')
    place(lid(2)).click()
    await expectToast('Moved Peas to Cupboard.')
    clickInToast('Undo')
    await vi.waitFor(() => expect(asked).toHaveLength(2))
    await openPlaces(app, 'Move to…')
    place(lid(3)).click()

    answer()
    await vi.waitFor(() => expect(readToasts()).toContain('Moved Peas to Shelf.'))
    clickInToast('Undo')

    await vi.waitFor(() => expect(asked).toEqual([lid(2), lid(1), lid(3), lid(1)]))
  })

  it('draws the row it moved to the end of a long list, to give it focus', async () => {
    const many = Array.from({ length: 80 }, (_, at) => ({ id: `item-${at}`, name: `Item ${at}`, state: 'Have' as const }))
    fake.pantry.locations[1]!.stock = many
    const app = await openReady()
    await openPlaces(app, 'Move to…')

    place(lid(2)).click()

    await expectFocusOnMenuOf(app, sid(1), lid(2))
  })

  it('says why it was refused and leaves the dialog open', async () => {
    let answer!: () => void
    const gate = new Promise<void>((resolve) => (answer = resolve))
    const app = await openReady({
      [`PUT ${pantryPath}/stock/${sid(1)}/location`]: async () => {
        await gate
        return makeProblemResponse(409, 'pantry-food-already-stocked', 'Already stocked.')
      },
    })
    await openPlaces(app, 'Move to…')

    place(lid(2)).click()

    await vi.waitFor(() => expect(place(lid(2)).disabled).toBe(true))
    // A browser drops focus from a button that is turned off; jsdom does not.
    findDialog()!.focus()
    answer()

    await expectToast('That food is already in the location.')
    await vi.waitFor(() => expect(document.activeElement).toBe(place(lid(2))))
    expect(title()).toBe('Move Peas to')
  })
})

describe('copying an item', () => {
  it('puts a copy there with its state, amount and date, says so, and Undo removes the copy only', async () => {
    const app = await openReady()
    await openPlaces(app, 'Copy to…')

    place(lid(2)).click()

    await expectFocusOnMenuOf(app, sid(1), lid(1))
    expect(fake.sent.copy).toEqual({ locationId: lid(2) })
    expect(held(lid(1))).toEqual([peas()])
    expect(held(lid(2))).toEqual([{ ...peas(), id: sid(2) }])
    await expectToast('Copied Peas to Cupboard.')
    clickInToast('Undo')
    await vi.waitFor(() => expect(held(lid(2))).toEqual([]))
    expect(held(lid(1))).toEqual([peas()])
    await vi.waitFor(() => expect(readToasts()).toEqual(['Undone.']))
  })

  it('copies an own item, and Undo removes the copy only', async () => {
    const mix = { id: sid(1), name: 'Frozen peas mix', state: 'Low' as const }
    fake.pantry.locations[0]!.stock = [mix]
    const app = await openReady()
    await openPlaces(app, 'Copy to…')

    place(lid(2)).click()

    await expectToast('Copied Frozen peas mix to Cupboard.')
    expect(held(lid(2))).toEqual([{ ...mix, id: sid(2) }])
    clickInToast('Undo')
    await vi.waitFor(() => expect(held(lid(2))).toEqual([]))
    expect(held(lid(1))).toEqual([mix])
  })

  it('waits for a state change on its way, so that the copy has the new state', async () => {
    fake.pantry.locations[0]!.stock = [makePeas()]
    const { release, routes } = holdFirstStateChange()
    const app = await openReady(routes)
    await chooseFromMenu(menuOf(app, sid(1)), 'Low')
    await openPlaces(app, 'Copy to…')

    place(lid(2)).click()
    await new Promise((done) => setTimeout(done, 50))
    expect(countSent(app, 'POST', '/copies')).toBe(0)
    release()

    await vi.waitFor(() => expect(held(lid(2)).map((stock) => stock.state)).toEqual(['Low']))
    expect(stockOf(sid(1)).state).toBe('Low')
  })

  it('says it was copied, with no Undo, when the answer does not show the copy', async () => {
    const app = await openReady({ [`POST ${pantryPath}/stock/${sid(1)}/copies`]: () => bump() })
    await openPlaces(app, 'Copy to…')

    place(lid(2)).click()

    await expectToast('Copied Peas to Cupboard.')
    expect([...document.querySelectorAll('[role="region"] li button')].map((button) => readText(button))).not.toContain('Undo')
  })

  it('says why it was refused and leaves the dialog open', async () => {
    const app = await openReady({
      [`POST ${pantryPath}/stock/${sid(1)}/copies`]: () => makeProblemResponse(404, 'no-such-pantry-location', 'Gone.'),
    })
    await openPlaces(app, 'Copy to…')

    place(lid(2)).click()

    await expectToast('That location is no longer there.')
    expect(title()).toBe('Copy Peas to')
  })
})
