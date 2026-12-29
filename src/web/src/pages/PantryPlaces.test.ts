import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useLiveStore } from '@/features/live/useLiveStore'
import { makeProblemResponse } from '@/test/authFakes'
import { hubs } from '@/test/liveHubFake'
import { chooseFromMenu } from '@/test/menus'
import {
  bump,
  clickInToast,
  countSent,
  fake,
  leavePantry,
  lid,
  location,
  makeCupboard,
  makeFreezer,
  makePeas,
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

  it('closes when the item is removed on another device', async () => {
    const app = await openReady()
    useLiveStore().connect(() => Promise.resolve(householdId))
    await vi.waitFor(() => expect(useLiveStore().live).toBe(true))
    await openPlaces(app, 'Move to…')
    fake.pantry = { locations: [makeFreezer(), makeCupboard()], version: 9 }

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

  it('draws the row it moved to the end of a long list, to give it focus', async () => {
    const many = Array.from({ length: 80 }, (_, at) => ({ id: `item-${at}`, name: `Item ${at}`, state: 'Have' as const }))
    fake.pantry.locations[1]!.stock = many
    const app = await openReady()
    await openPlaces(app, 'Move to…')

    place(lid(2)).click()

    await expectFocusOnMenuOf(app, sid(1), lid(2))
  })

  it('says why it was refused and leaves the dialog open', async () => {
    const app = await openReady({
      [`PUT ${pantryPath}/stock/${sid(1)}/location`]: () => makeProblemResponse(409, 'pantry-food-already-stocked', 'Already stocked.'),
    })
    await openPlaces(app, 'Move to…')

    place(lid(2)).click()

    await expectToast('That food is already in the location.')
    await vi.waitFor(() => expect(place(lid(2)).disabled).toBe(false))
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
