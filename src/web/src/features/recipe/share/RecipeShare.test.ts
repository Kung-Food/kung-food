import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { findEntryNamed, findMenuButton, findMenuEntries, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { findDialog, readText } from '@/test/queries'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const publicPath = `${base}/recipes/${soupId}/public-link`
const token = 'cmVjaXBlbGlua3JlY2lwZWxpbmtyZWNpcGVsaW5rcmVj'

let publicLink: string | null
let sent: string[]
let mounted: { stop: () => void; unmount: () => void } | null = null

/** Opens the recipe with a page `width` wide in a window 240 wider, for the side bar. */
async function openRecipe(width = 1200) {
  stubViewport(width + 240)
  stubContainerWidth(width)
  const app = await mountRoutedApp(
    `/recipes/${soupId}`,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${base}/recipes/${soupId}`]: () => Response.json(soup),
      [`GET ${base}/recipes/${soupId}/cookbooks`]: () => Response.json([]),
      [`GET ${base}/cookbooks`]: () => Response.json([]),
      [`GET ${publicPath}`]: () => Response.json({ path: publicLink, createdAt: publicLink ? '2026-12-28T09:30:00Z' : null }),
      [`PUT ${publicPath}`]: () => {
        sent.push('PUT')
        publicLink ??= `/r/${token}`
        return Response.json({ path: publicLink, createdAt: '2026-12-28T09:30:00Z' })
      },
      [`DELETE ${publicPath}`]: () => {
        sent.push('DELETE')
        publicLink = null
        return new Response(null, { status: 204 })
      },
    },
    true,
  )
  mounted = app
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

const findShareButton = (app: { root: HTMLElement }) => app.root.querySelector<HTMLButtonElement>('[data-recipe-share]')
const findPublicBox = () => findDialog()?.querySelector<HTMLButtonElement>('[data-public-page-on] [role="checkbox"]') ?? null
const findLink = () => findDialog()?.querySelector<HTMLInputElement>('[data-public-page-link]') ?? null
const closePanel = async () => {
  findDialog()!.querySelector<HTMLButtonElement>('[data-recipe-share-close]')!.click()
  await vi.waitFor(() => expect(findDialog()).toBeNull())
}

async function waitForLoadedPanel() {
  await vi.waitFor(() => expect(findPublicBox()?.disabled).toBe(false))
}

async function openPanel(app: { root: HTMLElement }) {
  findShareButton(app)!.focus()
  findShareButton(app)!.click()
  await waitForLoadedPanel()
}

beforeEach(async () => {
  publicLink = null
  sent = []
  localStorage.clear()
  sessionStorage.clear()
  await clearOffline()
})

afterEach(() => {
  mounted?.stop()
  mounted?.unmount()
  mounted = null
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('sharing a recipe', () => {
  it('has a Share button beside the More menu that opens a panel with only the public page', async () => {
    const app = await openRecipe()

    await openPanel(app)

    expect(findShareButton(app)!.getAttribute('aria-label')).toBe('Share')
    expect(readText(findDialog()!.querySelector('[role="heading"], h2'))).toBe(`Share ${soup.title}`)
    expect(findDialog()!.querySelector('[data-cookbook-share]')).toBeNull()
    findDialog()!.querySelector<HTMLElement>('[data-public-page] [data-info]')!.click()
    await vi.waitFor(() =>
      expect(readText(document.body)).toContain(
        "Use it to share this recipe with people who do not use Kung Food. It shows the recipe with its photo and notes, and changes you make show there too. Your household's name, your tags and the record of what you cooked are left out. Search engines are asked not to list it.",
      ),
    )
  })

  it.each([784, 1040])('keeps Share in the menu where a two-column header has no room for the button (page %i wide)', async (width) => {
    const app = await openRecipe(width)

    expect(findShareButton(app)).toBeNull()
    await openMenu(findMenuButton(app.root, 'More for this recipe')!)
    expect(findEntryNamed('Share')).toBeDefined()
  })

  it('has no Share button on a phone, and Share in the menu after Cookbooks, which gives focus back to the menu button', async () => {
    const app = await openRecipe(150)
    const trigger = findMenuButton(app.root, 'More for this recipe')!

    expect(findShareButton(app)).toBeNull()
    await openMenu(trigger)
    const names = findMenuEntries().map((entry) => readText(entry))
    expect(names.indexOf('Share')).toBe(names.indexOf('Cookbooks') + 1)
    findEntryNamed('Share')!.click()
    await waitForLoadedPanel()

    await closePanel()
    await vi.waitFor(() => expect(document.activeElement).toBe(trigger))
  })

  it('turns the page on, and shows the same link when it is opened again', async () => {
    const app = await openRecipe()
    await openPanel(app)

    findPublicBox()!.click()
    await vi.waitFor(() => expect(findLink()?.value).toBe(`${window.location.origin}/r/${token}`))
    await closePanel()
    await vi.waitFor(() => expect(document.activeElement).toBe(findShareButton(app)))
    await openPanel(app)

    await vi.waitFor(() => expect(findLink()?.value).toBe(`${window.location.origin}/r/${token}`))
    expect(sent).toEqual(['PUT'])
  })

  it('asks before turning the page off', async () => {
    publicLink = `/r/${token}`
    const app = await openRecipe()
    await openPanel(app)
    await vi.waitFor(() => expect(findLink()).not.toBeNull())

    findPublicBox()!.click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-public-page-off-confirm]')).not.toBeNull())
    expect(readText(document.body.querySelector('[data-public-page-warning]'))).toBe('The link stops working. Turning it on again makes a new one.')
    expect(sent).toEqual([])
    document.body.querySelector<HTMLElement>('[data-public-page-off-confirm]')!.click()

    await vi.waitFor(() => expect(findLink()).toBeNull())
    expect(findPublicBox()!.getAttribute('aria-checked')).toBe('false')
    expect(sent).toEqual(['DELETE'])
  })

  it('gives focus to the More button when the connection was lost while the panel was open', async () => {
    const app = await openRecipe()
    await openPanel(app)
    const online = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    window.dispatchEvent(new Event('offline'))
    await vi.waitFor(() => expect(findShareButton(app)!.disabled).toBe(true))

    await closePanel()

    await vi.waitFor(() => expect(document.activeElement).toBe(findMenuButton(app.root, 'More for this recipe')))
    online.mockReturnValue(true)
    window.dispatchEvent(new Event('online'))
  })

  it('is off without a connection, which the page says Share needs', async () => {
    const app = await openRecipe()
    const online = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(findShareButton(app)!.disabled).toBe(true))
    const line = app.root.querySelector('[data-offline-needs]')!
    expect(findShareButton(app)!.getAttribute('aria-describedby')).toBe(line.id)
    expect(readText(line)).toBe('These need a connection: plan, shopping, share, cooked, download, print and delete.')

    online.mockReturnValue(true)
    window.dispatchEvent(new Event('online'))
  })
})
