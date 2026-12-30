import 'fake-indexeddb/auto'
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ModelUsageDetail, RecipeDetail, RecipeTagSuggestionRequest, RecipeUpdate } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { findAnnouncement, findField, findNamedButton, openRow, pressButton, pressKey, settleEditor, typeInto } from '@/test/editor'
import { makeUsage } from '@/test/modelUsageFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { pressAndWait } from '@/test/pressAndWait'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'

const base = `/api/households/${householdId}`
const recipes = `${base}/recipes`
const answer = {
  tags: [
    { label: 'Soup', isNew: false },
    { label: 'Weeknight', isNew: false },
    { label: 'Lentils', isNew: true },
  ],
}

let model: ModelUsageDetail
let suggested: () => Response | Promise<Response>
let stored: RecipeDetail

type App = Awaited<ReturnType<typeof mountRoutedApp>>
const mounted: App[] = []

async function open(over: Partial<RecipeDetail> = {}, path = `/recipes/${soupId}/edit`) {
  stored = { ...soup, tags: ['Quick'], ...over }
  const app = await mountRoutedApp(path, {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/households': () => Response.json([household]),
    [`GET ${base}/model-usage`]: () => Response.json(model),
    [`GET ${recipes}/tags`]: () => Response.json([{ label: 'Weeknight', count: 2 }]),
    [`GET ${recipes}/${soupId}`]: () => Response.json(stored),
    [`PUT ${recipes}/${soupId}`]: () => Response.json({ ...stored, version: 2 }),
    [`POST ${recipes}/tag-suggestions`]: () => suggested(),
  })
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('[data-editor-bar]')).not.toBeNull())
  await settleEditor()
  return app
}

const findButton = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-suggest-tags]')
const findSuggestions = (app: App) => [...app.root.querySelectorAll<HTMLButtonElement>('[data-suggested-tag]')]
const readSuggestionNames = (app: App) => findSuggestions(app).map((button) => button.getAttribute('aria-label'))
const readTags = (app: App) => [...app.root.querySelectorAll('[data-tag-chip] > span')].map((e) => e.textContent?.trim())
const readRefusal = (app: App) => app.root.querySelector('[data-suggest-tags-refusal]')?.textContent?.trim()
const readNotice = (app: App) => app.root.querySelector('[data-tag-notice]')?.textContent?.trim()
const listAsks = (app: App) => app.requests.filter((r) => r.method === 'POST' && new URL(r.url).pathname === `${recipes}/tag-suggestions`)

async function ask(app: App) {
  await vi.waitFor(() => expect(findButton(app)).not.toBeNull())
  findButton(app)!.click()
  await vi.waitFor(() => expect(findSuggestions(app).length).toBeGreaterThan(0))
  await settleEditor()
}

async function press(app: App, name: string) {
  app.root.querySelector<HTMLButtonElement>(`[data-suggested-tag][aria-label="${name}"]`)!.click()
  await settleEditor()
}

async function waitForModelCheck(app: App) {
  await vi.waitFor(() => expect(app.requests.some((r) => r.url.endsWith('/model-usage'))).toBe(true))
  await settleEditor()
}

beforeAll(() => import('@/pages/RecipePage.vue'))

beforeEach(async () => {
  model = makeUsage()
  suggested = () => Response.json(answer)
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
})

describe('suggesting tags in the recipe editor', () => {
  it('sends what the editor holds now, unsaved changes included, and is busy while asking', async () => {
    let reply: (response: Response) => void = () => {}
    suggested = () => new Promise((resolve) => (reply = resolve))
    const app = await open()
    await typeInto(findField(app.root, 'title'), 'Red lentil soup')
    await openRow(app.root, 'Edit 4 garlic')
    await typeInto(findField(app.root, 'ingredientGroups[0].lines[1].text'), '5 garlic')
    await vi.waitFor(() => expect(findButton(app)).not.toBeNull())
    expect(listAsks(app)).toHaveLength(0)

    findButton(app)!.click()
    await vi.waitFor(() => expect(listAsks(app)).toHaveLength(1))
    await settleEditor()

    expect(findButton(app)!.disabled).toBe(true)
    expect(await listAsks(app)[0]!.json()).toEqual({
      title: 'Red lentil soup',
      ingredients: ['1/3 cup flour', '5 garlic', '1/2 to 1 tsp chilli', 'salt to taste', 'a handful of parsley, torn', '1 tbsp oil'],
      steps: ['Warm the oil.', 'Add the lentils.', 'Serve hot.'],
      tags: ['Quick'],
    } satisfies RecipeTagSuggestionRequest)
    reply(Response.json(answer))
    await vi.waitFor(() => expect(findButton(app)!.disabled).toBe(false))
  })

  it('shows each suggestion with its New mark and says how many there are', async () => {
    const app = await open()

    await ask(app)

    expect(readSuggestionNames(app)).toEqual(['Add tag Soup', 'Add tag Weeknight', 'Add new tag Lentils'])
    expect(findSuggestions(app).map((button) => button.textContent?.includes('New'))).toEqual([false, false, true])
    expect(findAnnouncement(app.root)).toBe('3 tags suggested.')
    expect(readTags(app)).toEqual(['Quick'])
  })

  it('makes a tapped suggestion a tag, moves to the next one, and Undo puts it back', async () => {
    const app = await open()
    await ask(app)

    await press(app, 'Add tag Weeknight')

    expect(readTags(app)).toEqual(['Quick', 'Weeknight'])
    expect(readSuggestionNames(app)).toEqual(['Add tag Soup', 'Add new tag Lentils'])
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Add new tag Lentils')

    await pressButton(app.root, 'Undo')

    expect(readTags(app)).toEqual(['Quick'])
    expect(readSuggestionNames(app)).toEqual(['Add tag Soup', 'Add tag Weeknight', 'Add new tag Lentils'])
  })

  it('moves to the one before after the last in the row, and to the tags, not a field where Enter saves, when none is left', async () => {
    suggested = () => Response.json({ tags: answer.tags.slice(0, 2) })
    const app = await open()
    await ask(app)

    await press(app, 'Add tag Weeknight')
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Add tag Soup')
    await press(app, 'Add tag Soup')

    expect(document.activeElement).toBe(app.root.querySelector('[data-tags-editor]'))
  })

  it('adds one tag for a key held down or a double click', async () => {
    const app = await open()
    await ask(app)
    const first = findSuggestions(app)[0]!

    const held = new KeyboardEvent('keydown', { key: 'Enter', repeat: true, bubbles: true, cancelable: true })
    first.dispatchEvent(held)
    first.dispatchEvent(new MouseEvent('click', { detail: 1, bubbles: true }))
    await settleEditor()
    findSuggestions(app)[0]!.dispatchEvent(new MouseEvent('click', { detail: 2, bubbles: true }))
    await settleEditor()

    expect(held.defaultPrevented).toBe(true)
    expect(readTags(app)).toEqual(['Quick', 'Soup'])
  })

  it('gives the button its focus back when the answer comes', async () => {
    const app = await open()
    await vi.waitFor(() => expect(findButton(app)).not.toBeNull())
    findButton(app)!.focus()
    findButton(app)!.click()
    findButton(app)!.blur()
    await vi.waitFor(() => expect(findSuggestions(app)).toHaveLength(3))
    await settleEditor()

    expect(document.activeElement).toBe(findButton(app))
  })

  it('says so when every tag suggested was added meanwhile', async () => {
    let reply: (response: Response) => void = () => {}
    suggested = () => new Promise((resolve) => (reply = resolve))
    const app = await open()
    await vi.waitFor(() => expect(findButton(app)).not.toBeNull())
    findButton(app)!.click()
    await vi.waitFor(() => expect(listAsks(app)).toHaveLength(1))
    const field = app.root.querySelector<HTMLInputElement>('[data-tags-editor] input')!
    await typeInto(field, 'soup')
    await pressKey(field, 'Enter')

    reply(Response.json({ tags: [{ label: 'Soup', isNew: false }] }))

    await vi.waitFor(() => expect(readNotice(app)).toBe('No other tag to suggest.'))
    await pressButton(app.root, 'Undo')
    expect(readSuggestionNames(app)).toEqual(['Add tag Soup'])
    expect(readNotice(app)).toBeUndefined()
  })

  it.each(['model-budget-spent', 'model-ceiling-reached'])('takes the button away, with the reason, on %s, until the recipe changes', async (slug) => {
    const detail = 'No more today.'
    suggested = () => makeProblemResponse(429, slug, detail)
    const app = await open()
    await vi.waitFor(() => expect(findButton(app)).not.toBeNull())
    findButton(app)!.click()

    await vi.waitFor(() => expect(readRefusal(app)).toBe(detail))
    expect(findButton(app)).toBeNull()

    await typeInto(findField(app.root, 'title'), 'Red lentil soup')
    expect(readRefusal(app)).toBeUndefined()
  })

  it('leaves the focus with a member who moved on while it asked', async () => {
    let reply: (response: Response) => void = () => {}
    suggested = () => new Promise((resolve) => (reply = resolve))
    const app = await open()
    await vi.waitFor(() => expect(findButton(app)).not.toBeNull())
    findButton(app)!.focus()
    findButton(app)!.click()
    await vi.waitFor(() => expect(listAsks(app)).toHaveLength(1))
    findField(app.root, 'title').focus()

    reply(Response.json(answer))
    await vi.waitFor(() => expect(findSuggestions(app)).toHaveLength(3))
    await settleEditor()

    expect(document.activeElement).toBe(findField(app.root, 'title'))
  })

  it('asks once for a key held down or a double click', async () => {
    const app = await open()
    await ask(app)
    const held = new KeyboardEvent('keydown', { key: 'Enter', repeat: true, bubbles: true, cancelable: true })

    findButton(app)!.dispatchEvent(held)
    findButton(app)!.dispatchEvent(new MouseEvent('click', { detail: 2, bubbles: true }))
    await settleEditor()

    expect(held.defaultPrevented).toBe(true)
    expect(listAsks(app)).toHaveLength(1)
  })

  it('keeps the list of the typed tag open under a press on a suggestion, so the suggestion does not move away', async () => {
    const app = await open()
    await ask(app)
    const press = new MouseEvent('mousedown', { bubbles: true, cancelable: true })

    findSuggestions(app)[0]!.dispatchEvent(press)

    expect(press.defaultPrevented).toBe(true)
  })

  it('keeps the list of the typed tag closed once the member is on the suggestions', async () => {
    const app = await open()
    await ask(app)
    await typeInto(app.root.querySelector<HTMLInputElement>('[data-tags-editor] input')!, 'week')
    expect(app.root.querySelector('[data-tag-suggestions]')).not.toBeNull()

    findSuggestions(app)[0]!.focus()
    await press(app, 'Add tag Soup')

    expect(app.root.querySelector('[data-tag-suggestions]')).toBeNull()
  })

  it('leaves the tags as they are when the recipe is saved without tapping one', async () => {
    const app = await open()
    await ask(app)
    await typeInto(findField(app.root, 'title'), 'Red lentil soup')

    await pressAndWait(findNamedButton(app.root, 'Save recipe')!)

    const put = app.requests.find((r) => r.method === 'PUT')!
    expect(((await put.json()) as RecipeUpdate).tags).toEqual(['Quick'])
  })

  it('says why an answer could not be used, and asks again for a new list', async () => {
    const detail = 'The model answered, but not in the form that was asked for, so nothing was kept.'
    suggested = () => makeProblemResponse(502, 'model-answer-not-usable', detail)
    const app = await open()
    await vi.waitFor(() => expect(findButton(app)).not.toBeNull())
    findButton(app)!.click()
    await vi.waitFor(() => expect(readRefusal(app)).toBe(detail))
    expect(findSuggestions(app)).toEqual([])

    suggested = () => Response.json({ tags: [{ label: 'Soup', isNew: false }] })
    await ask(app)

    expect(readRefusal(app)).toBeUndefined()
    suggested = () => Response.json({ tags: [{ label: 'Dinner', isNew: true }] })
    findButton(app)!.click()
    await vi.waitFor(() => expect(readSuggestionNames(app)).toEqual(['Add new tag Dinner']))
  })

  it.each([
    ['there is no model', { modelConfigured: false }],
    ['the budget is spent', { budgetSpent: true }],
  ])('offers no button when %s', async (_, usage) => {
    model = makeUsage(usage)
    const app = await open()
    await waitForModelCheck(app)
    expect(findButton(app)).toBeNull()
  })

  it('offers the button only with a connection', async () => {
    const onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true)
    const app = await open()
    await vi.waitFor(() => expect(findButton(app)).not.toBeNull())

    onLine.mockReturnValue(false)
    window.dispatchEvent(new Event('offline'))
    await settleEditor()

    expect(findButton(app)).toBeNull()
  })

  it('offers the button once the recipe has a title', async () => {
    const app = await open({}, '/recipes/new')
    await waitForModelCheck(app)
    expect(findButton(app)).toBeNull()

    await typeInto(findField(app.root, 'title'), 'Flatbread')

    expect(findButton(app)).not.toBeNull()
  })

  it('offers no button and no suggestion at 20 tags', async () => {
    const app = await open({ tags: Array.from({ length: 19 }, (_, at) => `own ${at}`) })
    await ask(app)

    await press(app, 'Add tag Soup')

    expect(findButton(app)).toBeNull()
    expect(findSuggestions(app)).toEqual([])
  })
})
