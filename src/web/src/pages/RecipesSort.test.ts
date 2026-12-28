import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeListItem } from '@/api'
import { clearOffline, writeOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { chooseOrder, findSortChoices, openSortMenu } from '@/test/sortMenu'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const makeItem = (id: string, title: string, createdAt: string, over: Partial<RecipeListItem> = {}): RecipeListItem => ({ id, title, createdAt, tags: [], ...over })
const list = [
  makeItem('a', 'Curry', '2026-12-01T00:00:00Z', { totalMinutes: 40 }),
  makeItem('b', 'Dal', '2026-12-03T00:00:00Z', { totalMinutes: 20 }),
  makeItem('c', 'Stew', '2026-12-02T00:00:00Z'),
]
let stocked = true
const answers = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: (request: Request) => Response.json(new URL(request.url).searchParams.has('q') ? [list[2], list[0], list[1]] : list),
  [`GET ${base}/recipes/tags`]: () => Response.json([]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/pantry/recipes`]: () => Response.json({ stocked, recipes: [] }),
}

async function open(path: string) {
  const app = await mountRoutedApp(path, answers, true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-list]')).not.toBeNull())
  return app
}
const readTitles = (root: HTMLElement) => [...root.querySelectorAll('[data-recipe-title]')].map((title) => title.textContent)
const readSortName = (root: HTMLElement) => root.querySelector('[data-sort-open]')!.getAttribute('aria-label')
const readChipNames = (root: HTMLElement) => [...root.querySelectorAll('[data-chip-row] button')].map((chip) => chip.textContent?.trim())
const describeChoices = () =>
  findSortChoices().map((choice) => `${choice.textContent?.trim()}${choice.getAttribute('aria-checked') === 'true' ? ' *' : ''}${choice.hasAttribute('data-disabled') ? ' off' : ''}`)
const listSearchSorts = (requests: Request[]) =>
  requests
    .map((request) => new URL(request.url))
    .filter((url) => url.searchParams.has('q'))
    .map((url) => url.searchParams.get('sort'))
const otherChoices = ['Name Z–A', 'Newest added', 'Recently edited', 'Recently viewed', 'Not cooked lately', 'Recently cooked', 'Best liked', 'Quickest', 'Fewest to buy', 'Use soon']

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  stocked = true
})

afterEach(() => vi.unstubAllGlobals())

describe('sorting the recipe list on a wide window', () => {
  beforeEach(() => stubViewport(1280))

  it('offers eleven orders from a button just before Filters that names the one in force', async () => {
    const app = await open('/recipes')
    const button = app.root.querySelector<HTMLElement>('[data-sort-open]')!

    expect(button.textContent?.trim()).toBe('Name A–Z')
    expect(readSortName(app.root)).toBe('Sort, Name A–Z')
    expect(button.compareDocumentPosition(app.root.querySelector('[data-filter-open]')!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()

    await openSortMenu(app.root)

    expect(describeChoices()).toEqual(['Name A–Z *', ...otherChoices])
    expect(document.body.querySelectorAll('[role="menu"] [role="separator"]')).toHaveLength(2)
  })

  it('keeps the order in the address, and takes it out again for Name A–Z', async () => {
    const app = await open('/recipes')

    await chooseOrder(app.root, 'quickest')

    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Dal', 'Curry', 'Stew']))
    expect(app.where().query.sort).toBe('quickest')
    expect(readSortName(app.root)).toBe('Sort, Quickest')
    expect(readChipNames(app.root)).not.toContain('Quickest')

    await chooseOrder(app.root, 'name')

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
    expect(readTitles(app.root)).toEqual(['Curry', 'Dal', 'Stew'])
  })

  it('shows Name A–Z as chosen for sort=name with no search', async () => {
    const app = await open('/recipes?sort=name')

    await openSortMenu(app.root)

    expect(describeChoices()[0]).toBe('Name A–Z *')
  })

  it('tells a screen reader the order once it is chosen, and nothing before', async () => {
    const app = await open('/recipes?sort=newest')
    const readNotice = () => app.root.querySelector('[data-sort-notice][role="status"]')!.textContent
    expect(readNotice()).toBe('')

    await chooseOrder(app.root, 'quickest')
    await vi.waitFor(() => expect(readNotice()).toBe('Sorted by Quickest.'))

    await chooseOrder(app.root, 'name')
    await vi.waitFor(() => expect(readNotice()).toBe('Sorted by Name A–Z.'))
  })

  it('empties what it told a screen reader when the order changes another way, so choosing it again is told again', async () => {
    const app = await open('/recipes')
    const readNotice = () => app.root.querySelector('[data-sort-notice]')!.textContent
    await chooseOrder(app.root, 'newest')
    await vi.waitFor(() => expect(readNotice()).toBe('Sorted by Newest added.'))

    await app.router.push('/recipes?sort=quickest')
    await vi.waitFor(() => expect(readNotice()).toBe(''))

    await chooseOrder(app.root, 'newest')
    await vi.waitFor(() => expect(readNotice()).toBe('Sorted by Newest added.'))
  })

  it('greys the two pantry orders when the pantry cannot answer', async () => {
    stocked = false
    const app = await open('/recipes')
    await vi.waitFor(() => expect(app.requests.some((request) => request.url.includes('/pantry/recipes'))).toBe(true))
    await app.settle()

    await openSortMenu(app.root)

    expect(describeChoices().filter((choice) => choice.endsWith(' off'))).toEqual(['Fewest to buy off', 'Use soon off'])
  })

  it('keeps the order when the filters are cleared', async () => {
    const app = await open('/recipes?sort=newest&time=30')

    app.root.querySelector<HTMLButtonElement>('[data-chip-key="all"]')!.click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes?sort=newest'))
    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Dal', 'Stew', 'Curry']))
  })

  it('starts a search at best match, with Name A–Z its own choice', async () => {
    const app = await open('/recipes?q=a')
    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Stew', 'Curry', 'Dal']))
    expect(readSortName(app.root)).toBe('Sort, Best match')

    await chooseOrder(app.root, 'name')
    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Curry', 'Dal', 'Stew']))
    expect(app.where().query.sort).toBe('name')

    await openSortMenu(app.root)
    expect(describeChoices().slice(0, 2)).toEqual(['Best match', 'Name A–Z *'])
    findSortChoices()[0]!.click()

    await vi.waitFor(() => expect(app.where().query.sort).toBeUndefined())
    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Stew', 'Curry', 'Dal']))
  })

  it('asks a search again only when the order is one the server sorts by', async () => {
    const app = await open('/recipes?q=a')
    await vi.waitFor(() => expect(listSearchSorts(app.requests)).toEqual([null]))

    await chooseOrder(app.root, 'quickest')
    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Dal', 'Curry', 'Stew']))
    await chooseOrder(app.root, 'liked')
    await chooseOrder(app.root, 'viewed')
    await app.settle()
    expect(listSearchSorts(app.requests)).toEqual([null])

    await chooseOrder(app.root, 'newest')
    await vi.waitFor(() => expect(listSearchSorts(app.requests)).toEqual([null, 'newest']))
    await chooseOrder(app.root, 'edited')
    await vi.waitFor(() => expect(listSearchSorts(app.requests)).toEqual([null, 'newest', 'edited']))
    await chooseOrder(app.root, 'not-cooked')
    await vi.waitFor(() => expect(listSearchSorts(app.requests)).toEqual([null, 'newest', 'edited', null]))
  })
})

describe('sorting the recipe list on a phone', () => {
  beforeEach(() => stubViewport(375))

  it('has an icon before Filters and shows a chosen order as a chip that takes it off', async () => {
    const app = await open('/recipes')
    const button = app.root.querySelector<HTMLElement>('[data-sort-open]')!
    expect(button.textContent?.trim()).toBe('')
    expect(button.compareDocumentPosition(app.root.querySelector('[data-filter-open]')!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(readChipNames(app.root)).toEqual([])

    await chooseOrder(app.root, 'newest')

    await vi.waitFor(() => expect(readChipNames(app.root)).toEqual(['Newest added']))
    expect(readSortName(app.root)).toBe('Sort, Newest added')

    app.root.querySelector<HTMLButtonElement>('[data-chip-key="order"]')!.click()

    await vi.waitFor(() => expect(app.where().query.sort).toBeUndefined())
    expect(readChipNames(app.root)).toEqual([])
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('[data-filter-open]')))
  })
})

describe('coming back to the recipe list', () => {
  const byNewest = ['Dal', 'Stew', 'Curry']
  beforeEach(() => stubViewport(1280))

  async function openSortedByNewest() {
    const app = await open('/recipes')
    await chooseOrder(app.root, 'newest')
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes?sort=newest'))
    return app
  }

  it('sorts by the order last chosen, whatever else the address asks for, and leaves the address alone', async () => {
    const app = await openSortedByNewest()
    await app.router.push('/about')

    await app.router.push('/recipes?time=60')
    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Dal', 'Curry']))
    expect(app.where().fullPath).toBe('/recipes?time=60')

    await app.router.push('/recipes')
    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(byNewest))
    expect(readSortName(app.root)).toBe('Sort, Newest added')
    expect(app.where().fullPath).toBe('/recipes')
  })

  it('sorts by name again once Name A–Z is chosen', async () => {
    const app = await openSortedByNewest()
    await chooseOrder(app.root, 'name')
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))

    await app.router.push('/about')
    await app.router.push('/recipes')
    await app.settle()

    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Curry', 'Dal', 'Stew']))
    expect(readSortName(app.root)).toBe('Sort, Name A–Z')
  })

  it('follows an order in the address without remembering it', async () => {
    const app = await openSortedByNewest()
    await app.router.push('/about')

    await app.router.push('/recipes?sort=quickest')
    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Dal', 'Curry', 'Stew']))

    await app.router.push('/about')
    await app.router.push('/recipes')
    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(byNewest))
  })

  it('keeps Best match to the search it was chosen in', async () => {
    const app = await openSortedByNewest()
    app.type(app.input('Search recipes'), 'a')
    await vi.waitFor(() => expect(app.where().query).toEqual({ q: 'a', sort: 'newest' }))

    await chooseOrder(app.root, 'best')
    await vi.waitFor(() => expect(app.where().query).toEqual({ q: 'a' }))
    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Stew', 'Curry', 'Dal']))

    app.type(app.input('Search recipes'), '')
    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(byNewest))
  })

  it('starts a new search at best match', async () => {
    const app = await openSortedByNewest()
    await app.router.push('/about')

    await app.router.push('/recipes?q=a')

    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Stew', 'Curry', 'Dal']))
    expect(readSortName(app.root)).toBe('Sort, Best match')
  })

  it('remembers an order chosen in a search', async () => {
    const app = await open('/recipes?q=a')
    await chooseOrder(app.root, 'newest')
    await app.router.push('/about')

    await app.router.push('/recipes')

    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(byNewest))
  })

  it('opens by name when the browser holds an order the list does not know', async () => {
    localStorage.setItem('kf-recipe-sort', 'by-colour')

    const app = await open('/recipes')

    expect(readSortName(app.root)).toBe('Sort, Name A–Z')
  })

  it('still sorts when the browser refuses storage', async () => {
    const refuse = () => {
      throw new DOMException('Denied', 'SecurityError')
    }
    vi.stubGlobal('localStorage', { ...localStorage, getItem: refuse, setItem: refuse, removeItem: refuse, clear: () => {} })

    const app = await openSortedByNewest()

    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(byNewest))
  })
})

describe('taking a remembered order off on a phone', () => {
  beforeEach(() => stubViewport(375))
  const takeOrderOff = (root: HTMLElement) => root.querySelector<HTMLButtonElement>('[data-chip-key="order"]')!.click()

  async function comeBack(app: Awaited<ReturnType<typeof open>>) {
    await app.router.push('/about')
    await app.router.push('/recipes')
    await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-list]')).not.toBeNull())
  }

  it('forgets it from the list', async () => {
    const app = await open('/recipes')
    await chooseOrder(app.root, 'pantry')
    await comeBack(app)
    await vi.waitFor(() => expect(readChipNames(app.root)).toEqual(['Fewest to buy']))

    takeOrderOff(app.root)
    await vi.waitFor(() => expect(readChipNames(app.root)).toEqual([]))
    await comeBack(app)

    expect(readSortName(app.root)).toBe('Sort, Name A–Z')
  })

  it('keeps it from a search', async () => {
    const app = await open('/recipes?q=a')
    await chooseOrder(app.root, 'newest')
    await vi.waitFor(() => expect(readChipNames(app.root)).toEqual(['Newest added']))

    takeOrderOff(app.root)
    await vi.waitFor(() => expect(readSortName(app.root)).toBe('Sort, Best match'))
    await comeBack(app)

    expect(readSortName(app.root)).toBe('Sort, Newest added')
  })
})

describe('sorting without a connection', () => {
  const fail = () => {
    throw new TypeError('Failed to fetch')
  }

  it('sorts the kept recipes and a search of them', async () => {
    stubViewport(1280)
    const first = await open('/recipes')
    await first.settle()
    first.stop()
    first.root.remove()
    const kept = list.map((recipe) => (recipe.title === 'Dal' ? recipe : { ...recipe, tags: ['soup'] }))
    await writeOffline(`recipes:${householdId}`, kept)
    localStorage.setItem('kf-signed-in', '1')
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await mountRoutedApp('/recipes?sort=newest', Object.fromEntries(Object.keys(answers).map((key) => [key, fail])), true)
    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Dal', 'Stew', 'Curry']))

    app.type(app.input('Search recipes'), 'soup')

    await vi.waitFor(() => expect(readTitles(app.root)).toEqual(['Stew', 'Curry']))
  })
})
