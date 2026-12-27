import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import type { RecipeListItem } from '@/api'
import { clearOffline, getOfflineEpoch, readOffline, writeOffline } from '@/features/offline/offlineStore'
import { keepMadeRecipe } from '@/features/recipe/recipeSource'
import { useRecipeRead } from '@/features/recipe/useRecipes'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { mountApp } from '@/test/mountApp'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { findRequests } from '@/test/queries'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const viewedAt = '2026-12-26T12:00:00+00:00'
const listed: RecipeListItem = { id: soupId, title: 'Lentil soup', createdAt: '2026-12-01T00:00:00Z', tags: [] }
const bread: RecipeListItem = { ...listed, id: '55555555-0000-4000-8000-000000000009', title: 'Soda bread' }
const answers = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes/${soupId}`]: () => Response.json(soup),
  [`PUT ${base}/recipes/${soupId}/view`]: () => Response.json({ lastViewedAt: viewedAt }),
}

async function openPage(path: string, table: Record<string, () => Response | Promise<Response>> = answers) {
  const app = await mountRoutedApp(path, table, true)
  await vi.waitFor(() => expect(app.root.textContent).toContain('Lentil soup'))
  await app.settle()
  return app
}
const countViews = (app: Awaited<ReturnType<typeof openPage>>) => findRequests(app, 'PUT', `${base}/recipes/${soupId}/view`).length
const readKeptList = () => readOffline<RecipeListItem[]>(`recipes:${householdId}`)

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  stubViewport(1280)
})

afterEach(() => {
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

describe('recording that a recipe was opened', () => {
  it('tells the server once from the recipe page and keeps the time in the list on the device, through a later save', async () => {
    await writeOffline(`recipes:${householdId}`, [listed, bread])

    const app = await openPage(`/recipes/${soupId}`)

    await vi.waitFor(async () => expect(await readKeptList()).toEqual([{ ...listed, lastViewedAt: viewedAt }, bread]))
    expect(countViews(app)).toBe(1)

    await keepMadeRecipe({ ...soup, title: 'Better soup' }, getOfflineEpoch())

    expect(await readKeptList()).toMatchObject([{ title: 'Better soup', lastViewedAt: viewedAt }, bread])
  })

  it('tells the server once from cook mode', async () => {
    const app = await openPage(`/recipes/${soupId}/cook`)

    await vi.waitFor(() => expect(countViews(app)).toBe(1))
  })

  it('tells nothing when the recipe is the copy saved on this device', async () => {
    await writeOffline(`recipe:${householdId}:${soupId}`, soup)

    const app = await openPage(`/recipes/${soupId}`, {
      ...answers,
      [`GET ${base}/recipes/${soupId}`]: () => makeProblemResponse(503, 'down', 'Down.'),
    })

    expect(app.root.textContent).toContain('Showing the copy saved on this device')
    expect(countViews(app)).toBe(0)
  })

  it('leaves the recipe on screen and says nothing when the server does not take it', async () => {
    const app = await openPage(`/recipes/${soupId}`, {
      ...answers,
      [`PUT ${base}/recipes/${soupId}/view`]: () => makeProblemResponse(500, 'broken', 'The view was not kept.'),
    })
    await vi.waitFor(() => expect(countViews(app)).toBe(1))
    await app.settle()

    expect(app.root.querySelector('h1')!.textContent).toContain('Lentil soup')
    expect(document.body.textContent).not.toContain('The view was not kept.')
  })

  it('shows the recipe while the server has not answered', async () => {
    const app = await openPage(`/recipes/${soupId}`, {
      ...answers,
      [`PUT ${base}/recipes/${soupId}/view`]: () => new Promise<Response>(() => {}),
    })

    expect(countViews(app)).toBe(1)
    expect(app.root.querySelector('h1')!.textContent).toContain('Lentil soup')
  })

  it('leaves a newer list alone that is kept while the time is being written', async () => {
    const newer = [listed, bread]
    await writeOffline(`recipes:${householdId}`, [listed])
    let answered = false
    let kept: Promise<void> | undefined
    const get = IDBObjectStore.prototype.get
    vi.spyOn(IDBObjectStore.prototype, 'get').mockImplementation(function (this: IDBObjectStore, key) {
      if (answered && key === `recipes:${householdId}`) kept ??= writeOffline(`recipes:${householdId}`, newer)
      return get.call(this, key)
    })

    await openPage(`/recipes/${soupId}`, {
      ...answers,
      [`PUT ${base}/recipes/${soupId}/view`]: () => {
        answered = true
        return Response.json({ lastViewedAt: viewedAt })
      },
    })
    await vi.waitFor(() => expect(kept).toBeDefined())
    await kept
    await flushPromises()

    expect((await readKeptList())!.map((recipe) => recipe.title)).toEqual(['Lentil soup', 'Soda bread'])
  })

  it('leaves the list of whoever signs in before the server answers alone', async () => {
    const app = await openPage(`/recipes/${soupId}`, {
      ...answers,
      [`PUT ${base}/recipes/${soupId}/view`]: async () => {
        await clearOffline()
        await writeOffline(`recipes:${householdId}`, [listed])
        return Response.json({ lastViewedAt: viewedAt })
      },
    })
    await vi.waitFor(async () => expect(await readKeptList()).toBeDefined())
    await app.settle()

    expect(await readKeptList()).toEqual([listed])
  })

  it('tells it once per opening: after a retry that works, and not again on a reload', async () => {
    let reads = 0
    const app = await mountRoutedApp('/settings', {
      ...answers,
      [`GET ${base}/recipes/${soupId}`]: () => (++reads === 1 ? makeProblemResponse(500, 'broken', 'Broken.') : Response.json(soup)),
    })
    let read!: ReturnType<typeof useRecipeRead>
    const Reader = defineComponent({
      setup() {
        read = useRecipeRead(soupId)
        return () => h('p', read.status.value)
      },
    })
    mountApp(() => h(Reader))
    await vi.waitFor(() => expect(read.status.value).toBe('failed'))
    expect(countViews(app)).toBe(0)

    await read.retry()
    await read.reload()
    await flushPromises()

    await vi.waitFor(() => expect(countViews(app)).toBe(1))
    expect(reads).toBe(3)
  })
})
