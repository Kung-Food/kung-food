import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { HouseholdDetail, HouseholdModelKeyDetail, HouseholdModelKeySave, ModelUsageDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { findAsk, findOpener, findPanel, findPanelFrame, openPanel } from '@/test/accountPage'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { clickElement, findRequests, readText } from '@/test/queries'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const keyPath = `${base}/model-key`
const otherId = '9a1f3c22-0000-4000-8000-000000000002'
const typedKey = 'test-key-not-real'

type Answer = (request: Request) => Response | Promise<Response>

const makeKey = (parts: Partial<HouseholdModelKeyDetail> = {}): HouseholdModelKeyDetail => ({
  provider: 'Anthropic',
  region: null,
  address: null,
  model: null,
  hasKey: true,
  savedAt: '2026-12-20T09:00:00Z',
  needsSavingAgain: false,
  ...parts,
})

let kept: HouseholdModelKeyDetail | null
let usage: ModelUsageDetail
let role: HouseholdDetail['role']
let browser: ReturnType<typeof stubPasskeyBrowser>
const mounted: { unmount: () => void; stop: () => void }[] = []

async function open(extra: Record<string, Answer> = {}) {
  const app = await mountRoutedApp(
    '/account',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/households': () => Response.json([{ ...household, role }]),
      [`GET ${base}/eaters`]: () => Response.json([]),
      [`GET ${base}/model-usage`]: () => Response.json({ ...usage, usesHouseholdKey: kept !== null }),
      [`GET ${keyPath}`]: () => Response.json({ key: kept }),
      [`PUT ${keyPath}`]: async (request) => {
        const save = (await request.json()) as HouseholdModelKeySave
        kept = makeKey({ provider: save.provider, address: save.address ?? null, region: save.region ?? null, model: save.model ?? null, hasKey: !!save.key })
        return Response.json({ key: kept })
      },
      [`DELETE ${keyPath}`]: () => {
        kept = null
        return new Response(null, { status: 204 })
      },
      [`POST ${keyPath}/test`]: () => new Response(null, { status: 204 }),
      ...extra,
    },
    true,
  )
  mounted.push(app)
  await vi.waitFor(() => expect(readUsage(app)).not.toBe('Loading…'))
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const readRow = (app: Mounted) => readText(app.root.querySelector('[data-account-row="ai-key"] [data-row-value]'))
const readUsage = (app: Mounted) => readText(app.root.querySelector('[data-model-usage-sentence]'))
const readPanel = () => readText(findPanel())
const find = <T extends HTMLElement = HTMLButtonElement>(selector: string) => findPanelFrame()?.querySelector<T>(selector) ?? null
const findButton = (label: string) => [...findPanelFrame()!.querySelectorAll('button')].find((b) => readText(b) === label)
const listLabels = () => [...findPanel()!.querySelectorAll('[data-ai-key-form] label')].map(readText)
const findField = (name: string) => find<HTMLInputElement>(`input[name="${name}"]`)!
const findSave = () => find('[data-ai-key-save]')!
const readValues = () => [...findPanel()!.querySelectorAll('[data-ai-key-form] input')].map((input) => (input as HTMLInputElement).value)

async function openKey(app: Mounted, selector: string) {
  await openPanel(app, 'ai-key')
  await vi.waitFor(() => expect(find(selector)).not.toBeNull())
}

async function choose(app: Mounted, provider: string) {
  const select = find<HTMLSelectElement>('select')!
  select.value = provider
  select.dispatchEvent(new Event('change', { bubbles: true }))
  await app.settle()
}

async function fill(app: Mounted, name: string, value: string) {
  app.type(findField(name), value)
  await app.settle()
}

beforeEach(() => {
  kept = null
  role = 'Owner'
  usage = { modelConfigured: true, budgetSpent: false, serverPaused: false, usesHouseholdKey: false, householdKeyNeedsSaving: false, spentUsd: 0.37, capUsd: 1, calls: 12, resetsAt: '2027-01-01T00:00:00Z' }
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => (app.stop(), app.unmount()))
  vi.unstubAllGlobals()
  browser.restore()
  document.body.innerHTML = ''
})

describe('the household’s own AI key on the account page', () => {
  it('is saved from the panel, after which the panel and both rows say so', async () => {
    const app = await open()
    await vi.waitFor(() => expect(readRow(app)).toBe('None'))
    await openKey(app, '[data-ai-key-form]')
    expect(readPanel()).toContain('Add a key to run AI features on your own provider account.')
    expect(findSave().disabled).toBe(true)

    await fill(app, 'model-api-key', typedKey)
    findSave().click()

    await expectToast('AI key saved.')
    await vi.waitFor(() => expect(find('[data-ai-key-test]')).not.toBeNull())
    expect(readText(find<HTMLElement>('[data-ai-key-saved]'))).toBe('ProviderAnthropicSaved20 December 2026')
    expect(findButton('Replace')).toBeDefined()
    expect(findButton('Remove')).toBeDefined()
    expect(readRow(app)).toBe('Anthropic')
    expect(readUsage(app)).toBe('AI runs on this household’s own key.')
    expect(await findRequests(app, 'PUT', keyPath)[0]!.json()).toEqual({ provider: 'Anthropic', key: typedKey })
  })

  it('asks only for the parts the chosen provider takes, and saves once they are filled in', async () => {
    const app = await open()
    await openKey(app, '[data-ai-key-form]')

    expect(listLabels()).toEqual(['Provider', 'Model', 'API key'])
    await choose(app, 'Bedrock')
    expect(listLabels()).toEqual(['Provider', 'Region', 'Model', 'API key'])
    await choose(app, 'OpenAI')
    expect(listLabels()).toEqual(['Provider', 'Model', 'API key'])
    await choose(app, 'OpenAICompatible')
    expect(listLabels()).toEqual(['Provider', 'Address', 'Model', 'API key'])
    expect(readPanel()).toContain('Leave empty if the service needs none.')
    await fill(app, 'model-address', 'https://models.example.com/v1')
    expect(findSave().disabled).toBe(true)
    await fill(app, 'model-name', 'example/model-1')
    expect(findSave().disabled).toBe(false)

    findSave().click()

    await vi.waitFor(() => expect(readRow(app)).toBe('models.example.com'))
    expect(await findRequests(app, 'PUT', keyPath)[0]!.json()).toEqual({ provider: 'OpenAICompatible', address: 'https://models.example.com/v1', model: 'example/model-1' })
  })

  it.each([
    { provider: 'Anthropic', region: undefined, suggested: 'claude-haiku-5-5', named: 'claude-sonnet-5-6' },
    { provider: 'Bedrock', region: 'us-east-1', suggested: 'global.anthropic.claude-haiku-5-5', named: 'global.anthropic.claude-sonnet-5-6' },
  ])('suggests a model for $provider, saves without one, and saves the one typed', async ({ provider, region, suggested, named }) => {
    const app = await open()
    await openKey(app, '[data-ai-key-form]')
    await choose(app, provider)
    expect(readPanel()).toContain(`We suggest ${suggested}. Leave empty to use it.`)
    if (region) await fill(app, 'model-region', region)
    await fill(app, 'model-api-key', typedKey)
    findSave().click()
    await vi.waitFor(() => expect(find('[data-ai-key-saved]')).not.toBeNull())

    await startReplacing(app)
    await fill(app, 'model-name', named)
    await fill(app, 'model-api-key', typedKey)
    findSave().click()

    await vi.waitFor(() => expect(readText(find<HTMLElement>('[data-ai-key-saved]'))).toContain(`Model${named}`))
    const [first, second] = await Promise.all(findRequests(app, 'PUT', keyPath).map((request) => request.json()))
    expect(first).toEqual({ provider, key: typedKey, region })
    expect(second).toEqual({ provider, key: typedKey, region, model: named })
  })

  it('suggests no model for a service whose models it does not know', async () => {
    const app = await open()
    await openKey(app, '[data-ai-key-form]')

    await choose(app, 'OpenAI')

    expect(readPanel()).not.toContain('We suggest')
  })

  it('shows a refusal of one part under that part and keeps what was typed', async () => {
    const refusal = 'That address does not lead to a public web server.'
    const app = await open({ [`PUT ${keyPath}`]: () => Response.json({ type: 'urn:kungfood:problem:model-key-invalid', status: 400, detail: refusal, field: 'address' }, { status: 400, headers: { 'Content-Type': 'application/problem+json' } }) })
    await openKey(app, '[data-ai-key-form]')
    await choose(app, 'OpenAICompatible')
    await fill(app, 'model-address', 'https://intranet.example.com/v1')
    await fill(app, 'model-name', 'example/model-1')
    await fill(app, 'model-api-key', typedKey)

    findSave().click()

    await vi.waitFor(() => expect(findField('model-address').getAttribute('aria-invalid')).toBe('true'))
    const described = findField('model-address').getAttribute('aria-describedby')!.split(' ')
    expect(described.map((id) => readText(document.getElementById(id))).join(' ')).toContain(refusal)
    expect(readValues()).toEqual(['https://intranet.example.com/v1', 'example/model-1', typedKey])
  })

  it('says a saved key works, sending one request however often Test is pressed', async () => {
    kept = makeKey()
    let answer!: () => void
    const app = await open({ [`POST ${keyPath}/test`]: () => new Promise((resolve) => (answer = () => resolve(new Response(null, { status: 204 })))) })
    await openKey(app, '[data-ai-key-test]')

    find('[data-ai-key-test]')!.click()
    find('[data-ai-key-test]')!.click()
    await vi.waitFor(() => expect(answer).toBeDefined())
    answer()

    await vi.waitFor(() => expect(readText(find<HTMLElement>('[data-ai-key-result]'))).toBe('The key works.'))
    expect(findRequests(app, 'POST', `${keyPath}/test`)).toHaveLength(1)
  })

  it('says why a test failed, and drops that once the key is replaced', async () => {
    kept = makeKey()
    const refusal = 'This household’s AI provider refused the call.'
    const app = await open({ [`POST ${keyPath}/test`]: () => makeProblemResponse(503, 'household-model-key-not-usable', refusal) })
    await openKey(app, '[data-ai-key-test]')

    find('[data-ai-key-test]')!.click()
    await vi.waitFor(() => expect(readText(find<HTMLElement>('[data-ai-key-result]'))).toBe(refusal))
    find('[data-ai-key-replace]')!.click()
    await vi.waitFor(() => expect(find('[data-ai-key-form]')).not.toBeNull())
    await fill(app, 'model-api-key', typedKey)
    findSave().click()

    await vi.waitFor(() => expect(find('[data-ai-key-saved]')).not.toBeNull())
    expect(find<HTMLElement>('[data-ai-key-result]')).toBeNull()
  })

  it('reads the key again when a test finds none', async () => {
    kept = makeKey()
    const app = await open({
      [`POST ${keyPath}/test`]: () => {
        kept = null
        return makeProblemResponse(404, 'no-model-key', 'This household has no AI key of its own to test.')
      },
    })
    await openKey(app, '[data-ai-key-test]')

    find('[data-ai-key-test]')!.click()

    await vi.waitFor(() => expect(find('[data-ai-key-form]')).not.toBeNull())
    expect(readRow(app)).toBe('None')
  })

  it('fills in every part but the key when replacing it, and goes back on Cancel', async () => {
    kept = makeKey({ provider: 'OpenAICompatible', address: 'https://models.example.com/v1', model: 'example/model-1' })
    const app = await open()
    await openKey(app, '[data-ai-key-replace]')

    find('[data-ai-key-replace]')!.click()
    await vi.waitFor(() => expect(find('[data-ai-key-form]')).not.toBeNull())

    expect(readValues()).toEqual(['https://models.example.com/v1', 'example/model-1', ''])

    await choose(app, 'OpenAI')
    expect(findSave().disabled).toBe(true)
    find('[data-ai-key-cancel]')!.click()
    await vi.waitFor(() => expect(find('[data-ai-key-saved]')).not.toBeNull())
    expect(findRequests(app, 'PUT', keyPath)).toHaveLength(0)
  })

  it('is removed once that is confirmed, and AI is back on the server’s limit', async () => {
    kept = makeKey()
    const app = await open()
    await openKey(app, '[data-ai-key-remove]')

    find('[data-ai-key-remove]')!.click()
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())
    expect(readText(findAsk())).toContain('This household goes back to this server’s AI, if it has any, and its limits. To use this key again you have to type it.')
    expect(findRequests(app, 'DELETE', keyPath)).toHaveLength(0)
    clickElement(findAsk()!.querySelector('[data-ai-key-remove-confirm]'))

    await expectToast('AI key removed.')
    await vi.waitFor(() => expect(readRow(app)).toBe('None'))
    await vi.waitFor(() => expect(readUsage(app)).toBe('$0.37 of $1.00'))
  })

  it.each([
    [{ needsSavingAgain: true }, 'The saved key can no longer be opened. Save it again.'],
    [{ provider: null }, 'This server does not know the saved provider. Choose one and save the key again.'],
  ])('opens on the form saying why when the kept key cannot be used (%o)', async (parts, why) => {
    kept = makeKey(parts)
    usage = { ...usage, householdKeyNeedsSaving: true }
    const app = await open()
    await vi.waitFor(() => expect(readRow(app)).toBe('Needs saving again'))
    expect(readUsage(app)).toBe('The household’s AI key needs saving again.')

    await openKey(app, '[data-ai-key-form]')

    expect(readPanel()).toContain(why)
    expect(find('[data-ai-key-remove]')).not.toBeNull()
    expect(find('[data-ai-key-test]')).toBeNull()
  })

  it('has no row for a member who does not own the household, who is still told the key needs saving', async () => {
    role = 'Member'
    usage = { ...usage, householdKeyNeedsSaving: true }

    const app = await open()

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-account-row="household"]'))).toContain(household.name))
    expect(app.root.querySelector('[data-account-row="ai-key"]')).toBeNull()
    expect(readUsage(app)).toBe('The household’s AI key needs saving again.')
    expect(findRequests(app, 'GET', keyPath)).toHaveLength(0)
  })

  it.each([
    [{ capUsd: 0 }, 'AI is not included for this household.'],
    [{ modelConfigured: false }, 'No model is set up on this server.'],
  ])('points an owner with no AI to adding a key, and no other member (%o)', async (parts, sentence) => {
    usage = { ...usage, ...parts }

    const owned = await open()
    await vi.waitFor(() => expect(readUsage(owned)).toBe(`${sentence} Add a key of your own below.`))
    role = 'Member'
    mounted.splice(0).forEach((app) => (app.stop(), app.unmount()))
    document.body.innerHTML = ''
    const member = await open()

    await vi.waitFor(() => expect(readText(member.root.querySelector('[data-account-row="household"]'))).toContain(household.name))
    expect(readUsage(member)).toBe(sentence)
  })

  it('forgets the typed key once the panel is closed', async () => {
    const app = await open()
    await openKey(app, '[data-ai-key-form]')
    await fill(app, 'model-api-key', typedKey)

    clickElement(findPanelFrame()!.querySelector('[aria-label="Close"]'))
    await vi.waitFor(() => expect(findPanel()).toBeNull())
    await openKey(app, '[data-ai-key-form]')

    expect(findField('model-api-key').value).toBe('')
    expect(document.body.innerHTML + JSON.stringify(localStorage)).not.toContain(typedKey)
  })

  it('names the key’s reveal button for the key', async () => {
    const app = await open()
    await openKey(app, '[data-ai-key-form]')

    expect(findField('model-api-key').type).toBe('password')
    expect(find('[aria-label="Show key"]')).not.toBeNull()
  })

  it('says it needs a connection, and nothing in the panel can be changed', async () => {
    kept = makeKey()
    const app = await open()
    await openKey(app, '[data-ai-key-test]')

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(readRow(app)).toBe('Needs a connection'))
    expect(readPanel()).toContain('Changing the household needs a connection.')
    expect(['test', 'replace', 'remove'].map((name) => find(`[data-ai-key-${name}]`)!.disabled)).toEqual([true, true, true])
  })

  it('closes the panel on a switch of household and shows the other one’s key', async () => {
    kept = makeKey()
    const other = { ...household, id: otherId, name: 'Cabin', role: 'Owner' as const }
    const app = await open({
      'GET /api/households': () => Response.json([{ ...household, role: 'Owner' }, other]),
      [`GET /api/households/${otherId}/eaters`]: () => Response.json([]),
      [`GET /api/households/${otherId}/model-usage`]: () => Response.json(usage),
      [`GET /api/households/${otherId}/model-key`]: () => Response.json({ key: null }),
    })
    await vi.waitFor(() => expect(readRow(app)).toBe('Anthropic'))
    await openPanel(app, 'ai-key')

    await useHouseholdStore().choose(otherId)

    await vi.waitFor(() => expect(findPanel()).toBeNull())
    await vi.waitFor(() => expect(readRow(app)).toBe('None'))
    expect(findOpener(app, 'ai-key')).not.toBeNull()
  })

  it('closes the panel and drops the row when the account stops owning the household', async () => {
    const app = await open({
      [`PUT ${keyPath}`]: () => {
        role = 'Member'
        return makeProblemResponse(403, 'owner-only', 'Only an owner of the household may see or change its model key.')
      },
    })
    await openKey(app, '[data-ai-key-form]')
    await fill(app, 'model-api-key', typedKey)

    findSave().click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-account-row="ai-key"]')).toBeNull())
    await vi.waitFor(() => expect(findPanel()).toBeNull())
  })

  const compatible = { provider: 'OpenAICompatible' as const, address: 'https://models.example.com/v1', model: 'example/model-1' }

  /** Holds an answer until the test lets it go. */
  function holdAnswer(answer: () => Response) {
    let release: (() => void) | undefined
    return {
      answer: () => new Promise<Response>((resolve) => (release = () => resolve(answer()))),
      release: async () => {
        await vi.waitFor(() => expect(release).toBeDefined())
        release!()
      },
    }
  }

  const refuse = (slug: string, status: number, detail: string, extra: object = {}) =>
    Response.json({ type: `urn:kungfood:problem:${slug}`, status, detail, ...extra }, { status, headers: { 'Content-Type': 'application/problem+json' } })

  async function closeKey() {
    clickElement(findPanelFrame()!.querySelector('[aria-label="Close"]'))
    await vi.waitFor(() => expect(findPanel()).toBeNull())
  }

  async function startReplacing(app: Mounted) {
    await openKey(app, '[data-ai-key-replace]')
    find('[data-ai-key-replace]')!.click()
    await vi.waitFor(() => expect(find('[data-ai-key-form]')).not.toBeNull())
  }

  async function startSaving(app: Mounted) {
    await openKey(app, '[data-ai-key-form]')
    await fill(app, 'model-api-key', typedKey)
    findSave().focus()
    findSave().click()
  }

  const readFocus = () => {
    const active = document.activeElement
    if (!active || active === document.body) return 'body'
    return active.getAttributeNames().find((name) => name.startsWith('data-ai-key')) ?? active.getAttribute('name') ?? active.tagName
  }

  it('puts the rows right when the panel is closed before the save is answered', async () => {
    const held = holdAnswer(() => Response.json({ key: (kept = makeKey()) }))
    const app = await open({ [`PUT ${keyPath}`]: held.answer })
    await startSaving(app)
    await closeKey()

    await held.release()

    await vi.waitFor(() => expect(readRow(app)).toBe('Anthropic'))
    await vi.waitFor(() => expect(readUsage(app)).toBe('AI runs on this household’s own key.'))
  })

  it('reads the household again when a save is refused after the panel is closed', async () => {
    const held = holdAnswer(() => {
      role = 'Member'
      return refuse('owner-only', 403, 'Only an owner of the household may see or change its model key.')
    })
    const app = await open({ [`PUT ${keyPath}`]: held.answer })
    await startSaving(app)
    await closeKey()

    await held.release()

    await vi.waitFor(() => expect(app.root.querySelector('[data-account-row="ai-key"]')).toBeNull())
  })

  it('leaves another household’s rows alone when a save is answered after the switch', async () => {
    const other = { ...household, id: otherId, name: 'Cabin', role: 'Owner' as const }
    const held = holdAnswer(() => Response.json({ key: makeKey() }))
    const app = await open({
      'GET /api/households': () => Response.json([{ ...household, role: 'Owner' }, other]),
      [`GET /api/households/${otherId}/eaters`]: () => Response.json([]),
      [`GET /api/households/${otherId}/model-usage`]: () => Response.json(usage),
      [`GET /api/households/${otherId}/model-key`]: () => Response.json({ key: null }),
      [`PUT ${keyPath}`]: held.answer,
    })
    await startSaving(app)
    await useHouseholdStore().choose(otherId)
    await vi.waitFor(() => expect(readRow(app)).toBe('None'))
    const countReads = () => ['model-key', 'model-usage'].map((end) => findRequests(app, 'GET', `/api/households/${otherId}/${end}`).length)
    const before = countReads()

    await held.release()
    await expectToast('AI key saved.')
    await app.settle()

    expect(countReads()).toEqual(before)
    expect(readRow(app)).toBe('None')
    expect(readUsage(app)).toBe('$0.37 of $1.00')
  })

  it('puts the rows right when a test finds the key can no longer be opened', async () => {
    kept = makeKey()
    const app = await open({
      [`POST ${keyPath}/test`]: () => {
        kept = makeKey({ needsSavingAgain: true })
        usage = { ...usage, householdKeyNeedsSaving: true }
        return refuse('household-model-key-not-usable', 503, 'It can no longer be opened.', { reason: 'needs-saving-again' })
      },
    })
    await openKey(app, '[data-ai-key-test]')

    find('[data-ai-key-test]')!.click()

    await vi.waitFor(() => expect(readRow(app)).toBe('Needs saving again'))
    await vi.waitFor(() => expect(readUsage(app)).toBe('The household’s AI key needs saving again.'))
  })

  it.each([{ needsSavingAgain: false }, { needsSavingAgain: true }])('needs the key typed again for another service that has one (%o)', async (parts) => {
    kept = makeKey({ ...compatible, ...parts })
    const app = await open()
    if (parts.needsSavingAgain) await openKey(app, '[data-ai-key-form]')
    else await startReplacing(app)

    expect(findSave().disabled).toBe(true)
    expect(readPanel()).toContain('Type it again.')
    expect(readPanel()).not.toContain('needs none')
    await fill(app, 'model-api-key', typedKey)
    expect(findSave().disabled).toBe(false)
  })

  it('says a saved service has no key', async () => {
    kept = makeKey({ ...compatible, hasKey: false })
    const app = await open()

    await openKey(app, '[data-ai-key-saved]')

    expect(readText(find<HTMLElement>('[data-ai-key-saved]'))).toContain('API keyNone')
  })

  it('disables every field while saving', async () => {
    const held = holdAnswer(() => Response.json({ key: (kept = makeKey()) }))
    const app = await open({ [`PUT ${keyPath}`]: held.answer })
    await openKey(app, '[data-ai-key-form]')
    await choose(app, 'OpenAICompatible')
    await fill(app, 'model-address', compatible.address)
    await fill(app, 'model-name', compatible.model)

    findSave().click()
    await app.settle()

    expect([...findPanel()!.querySelectorAll<HTMLInputElement>('[data-ai-key-form] :is(select, input)')].map((e) => e.disabled)).toEqual([true, true, true, true])
    await held.release()
  })

  it('puts focus on the refused field', async () => {
    const app = await open({ [`PUT ${keyPath}`]: () => refuse('model-key-invalid', 400, 'A key is plain ASCII.', { field: 'key' }) })

    await startSaving(app)

    await vi.waitFor(() => expect(readFocus()).toBe('model-api-key'))
  })

  it('shows as a toast a refusal of a part it does not ask for', async () => {
    const app = await open({ [`PUT ${keyPath}`]: () => refuse('model-key-invalid', 400, 'Bedrock needs a region.', { field: 'region' }) })

    await startSaving(app)

    await expectToast('Bedrock needs a region.')
  })

  it('sends one save however often the form is submitted', async () => {
    const held = holdAnswer(() => Response.json({ key: (kept = makeKey()) }))
    const app = await open({ [`PUT ${keyPath}`]: held.answer })
    await openKey(app, '[data-ai-key-form]')
    await fill(app, 'model-api-key', typedKey)
    const form = find<HTMLFormElement>('[data-ai-key-form]')!

    for (let press = 0; press < 2; press++) form.dispatchEvent(new Event('submit', { cancelable: true }))
    await held.release()
    await expectToast('AI key saved.')

    expect(findRequests(app, 'PUT', keyPath)).toHaveLength(1)
  })

  it('leaves focus in another panel when a save is answered late', async () => {
    const held = holdAnswer(() => Response.json({ key: (kept = makeKey()) }))
    const app = await open({ [`PUT ${keyPath}`]: held.answer })
    await startSaving(app)
    await openPanel(app, 'data')
    const opener = findOpener(app, 'data')!
    opener.focus()

    await held.release()
    await vi.waitFor(() => expect(readRow(app)).toBe('Anthropic'))
    await app.settle()

    expect(document.activeElement).toBe(opener)
  })

  it('drops the typed key when the provider changes, and the model of another provider', async () => {
    kept = makeKey(compatible)
    const app = await open()
    await startReplacing(app)
    await fill(app, 'model-api-key', typedKey)

    await choose(app, 'OpenAI')
    expect(readValues()).toEqual(['', ''])
    await fill(app, 'model-name', 'typed-for-openai')
    await choose(app, 'OpenAICompatible')

    expect(readValues()).toEqual([compatible.address, compatible.model, ''])
  })

  it('sends no model typed under a provider that was then changed', async () => {
    const app = await open()
    await openKey(app, '[data-ai-key-form]')
    await choose(app, 'OpenAI')
    await fill(app, 'model-name', 'typed-for-openai')
    await choose(app, 'Anthropic')
    await fill(app, 'model-api-key', typedKey)

    findSave().click()
    await expectToast('AI key saved.')

    expect(await findRequests(app, 'PUT', keyPath)[0]!.json()).toEqual({ provider: 'Anthropic', key: typedKey })
  })

  it('does not let the browser fill in the member’s own password', async () => {
    const app = await open()

    await openKey(app, '[data-ai-key-form]')

    expect(findField('model-api-key').getAttribute('autocomplete')).toBe('new-password')
  })

  it('announces the result of a test in a line that is always there', async () => {
    kept = makeKey()
    const app = await open()
    await openKey(app, '[data-ai-key-test]')
    const line = find<HTMLElement>('[data-ai-key-announcement]')!
    expect([line.getAttribute('role'), readText(line)]).toEqual(['status', ''])

    find('[data-ai-key-test]')!.click()

    await vi.waitFor(() => expect(readText(line)).toBe('The key works.'))
    expect(find<HTMLElement>('[data-ai-key-result]')!.getAttribute('role')).toBe('none')
  })

  it('gives focus back to Test when it fell away during the test', async () => {
    kept = makeKey()
    const held = holdAnswer(() => new Response(null, { status: 204 }))
    const app = await open({ [`POST ${keyPath}/test`]: held.answer })
    await openKey(app, '[data-ai-key-test]')
    find('[data-ai-key-test]')!.focus()
    find('[data-ai-key-test]')!.click()
    ;(document.activeElement as HTMLElement).blur()

    await held.release()

    await vi.waitFor(() => expect(readFocus()).toBe('data-ai-key-test'))
  })

  it('gives focus back to Save when it fell away during a save that failed', async () => {
    const held = holdAnswer(() => refuse('server-error', 500, 'Broken.'))
    const app = await open({ [`PUT ${keyPath}`]: held.answer })
    await startSaving(app)
    ;(document.activeElement as HTMLElement).blur()

    await held.release()

    await vi.waitFor(() => expect(readFocus()).toBe('data-ai-key-save'))
  })

  it('shows nothing of a test answered after Replace', async () => {
    kept = makeKey()
    const held = holdAnswer(() => new Response(null, { status: 204 }))
    const app = await open({ [`POST ${keyPath}/test`]: held.answer })
    await openKey(app, '[data-ai-key-test]')
    find('[data-ai-key-test]')!.click()
    find('[data-ai-key-replace]')!.click()
    await vi.waitFor(() => expect(find('[data-ai-key-form]')).not.toBeNull())

    await held.release()
    await app.settle()
    find('[data-ai-key-cancel]')!.click()
    await vi.waitFor(() => expect(find('[data-ai-key-saved]')).not.toBeNull())

    expect(find<HTMLElement>('[data-ai-key-result]')).toBeNull()
  })

  it('moves focus to what follows a save, a cancel and a removal', async () => {
    const app = await open()
    await startSaving(app)
    await vi.waitFor(() => expect(readFocus()).toBe('data-ai-key-test'))

    find('[data-ai-key-replace]')!.click()
    await vi.waitFor(() => expect(readFocus()).toBe('model-provider'))
    find('[data-ai-key-cancel]')!.click()
    await vi.waitFor(() => expect(readFocus()).toBe('data-ai-key-replace'))

    find('[data-ai-key-remove]')!.click()
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())
    clickElement(findAsk()!.querySelector('[data-ai-key-remove-confirm]'))
    await vi.waitFor(() => expect(readFocus()).toBe('model-provider'))
  })

  it('disables every field of the form with no connection', async () => {
    const app = await open()
    await openKey(app, '[data-ai-key-form]')
    await choose(app, 'OpenAICompatible')
    await fill(app, 'model-address', compatible.address)
    await fill(app, 'model-name', compatible.model)

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(findSave().disabled).toBe(true))
    expect([...findPanel()!.querySelectorAll<HTMLInputElement>('[data-ai-key-form] :is(select, input)')].map((e) => e.disabled)).toEqual([true, true, true, true])
  })

  const goOffline = () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))
  }
  const goOnline = () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: true })
    window.dispatchEvent(new Event('online'))
  }
  const refuseNeedingSave = () => {
    kept = makeKey({ needsSavingAgain: true })
    return refuse('household-model-key-not-usable', 503, 'It can no longer be opened.', { reason: 'needs-saving-again' })
  }
  const refuseForbidden = () => {
    role = 'Member'
    return refuse('owner-only', 403, 'Only an owner.')
  }

  async function moveToDataRow(app: Mounted) {
    const row = findOpener(app, 'data')!
    row.focus()
    return row
  }

  async function startTest(app: Mounted) {
    await openKey(app, '[data-ai-key-test]')
    find('[data-ai-key-test]')!.focus()
    find('[data-ai-key-test]')!.click()
  }

  async function confirmRemoval(app: Mounted) {
    await openKey(app, '[data-ai-key-remove]')
    find('[data-ai-key-remove]')!.click()
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())
    clickElement(findAsk()!.querySelector('[data-ai-key-remove-confirm]'))
  }

  it.each([
    { name: 'a save', answer: () => Response.json({ key: (kept = makeKey()) }), seen: (app: Mounted) => expect(readRow(app)).toBe('Anthropic') },
    { name: 'a refused field', answer: () => refuse('model-key-invalid', 400, 'Bad key.', { field: 'key' }), seen: () => expect(readPanel()).toContain('Bad key.') },
  ])('leaves focus where the person moved it during $name', async ({ answer, seen }) => {
    const held = holdAnswer(answer)
    const app = await open({ [`PUT ${keyPath}`]: held.answer })
    await startSaving(app)
    const row = await moveToDataRow(app)

    await held.release()
    await vi.waitFor(() => seen(app))
    await app.settle()

    expect(document.activeElement).toBe(row)
  })

  it('leaves focus where the person moved it after a removal', async () => {
    kept = makeKey()
    let reads = 0
    const held = holdAnswer(() => Response.json({ key: kept }))
    const app = await open({ [`GET ${keyPath}`]: () => (++reads > 2 ? held.answer() : Response.json({ key: kept })) })
    await confirmRemoval(app)
    await vi.waitFor(() => expect(reads).toBe(3))
    await vi.waitFor(() => expect(findAsk()).toBeNull())
    const row = await moveToDataRow(app)

    await held.release()
    await vi.waitFor(() => expect(readRow(app)).toBe('None'))
    await app.settle()

    expect(document.activeElement).toBe(row)
  })

  it('leaves focus where the person moved it during a test', async () => {
    kept = makeKey()
    const held = holdAnswer(refuseNeedingSave)
    const app = await open({ [`POST ${keyPath}/test`]: held.answer })
    await startTest(app)
    const row = await moveToDataRow(app)

    await held.release()
    await vi.waitFor(() => expect(find('[data-ai-key-broken]')).not.toBeNull())
    await app.settle()

    expect(document.activeElement).toBe(row)
  })

  it('says why a test found the key needing a save, and moves to the form', async () => {
    kept = makeKey()
    const app = await open({ [`POST ${keyPath}/test`]: refuseNeedingSave })

    await startTest(app)

    await vi.waitFor(() => expect(find('[data-ai-key-broken]')).not.toBeNull())
    await vi.waitFor(() => expect(readFocus()).toBe('model-provider'))
    expect(readText(find<HTMLElement>('[data-ai-key-announcement]'))).toBe('It can no longer be opened.')
  })

  it('moves to the form when a test finds no key', async () => {
    kept = makeKey()
    const app = await open({
      [`POST ${keyPath}/test`]: () => {
        kept = null
        return refuse('no-model-key', 404, 'There is no key.')
      },
    })

    await startTest(app)

    await expectToast('There is no key.')
    await vi.waitFor(() => expect(readFocus()).toBe('model-provider'))
  })

  it.each([
    { name: 'finds the key needing a save', answer: refuseNeedingSave },
    { name: 'is refused', answer: () => refuse('household-model-key-not-usable', 503, 'Refused.', { reason: 'refused' }) },
  ])('leaves the Replace form alone when an earlier test $name', async ({ answer }) => {
    kept = makeKey()
    const held = holdAnswer(answer)
    const app = await open({ [`POST ${keyPath}/test`]: held.answer })
    await openKey(app, '[data-ai-key-test]')
    find('[data-ai-key-test]')!.click()
    find('[data-ai-key-replace]')!.click()
    await vi.waitFor(() => expect(find('[data-ai-key-form]')).not.toBeNull())
    await fill(app, 'model-api-key', typedKey)

    await held.release()
    await new Promise((resolve) => setTimeout(resolve, 20))
    await app.settle()

    expect(findField('model-api-key').value).toBe(typedKey)
    expect(readText(find<HTMLElement>('[data-ai-key-announcement]'))).toBe('')
  })

  it('tests a new key while the test of the old one is unanswered', async () => {
    kept = makeKey()
    const held = holdAnswer(() => new Response(null, { status: 204 }))
    const app = await open({
      [`POST ${keyPath}/test`]: held.answer,
      [`PUT ${keyPath}`]: () => Response.json({ key: (kept = makeKey({ savedAt: '2026-12-21T09:00:00Z' })) }),
    })
    await openKey(app, '[data-ai-key-test]')
    find('[data-ai-key-test]')!.click()
    find('[data-ai-key-replace]')!.click()
    await vi.waitFor(() => expect(find('[data-ai-key-form]')).not.toBeNull())
    await fill(app, 'model-api-key', typedKey)

    findSave().click()

    await vi.waitFor(() => expect(find('[data-ai-key-saved]')).not.toBeNull())
    expect(find('[data-ai-key-test]')!.disabled).toBe(false)
  })

  it('keeps the question open while the key is being removed', async () => {
    kept = makeKey()
    const held = holdAnswer(() => new Response(null, { status: 204 }))
    const app = await open({ [`DELETE ${keyPath}`]: held.answer })
    await confirmRemoval(app)
    await app.settle()

    findAsk()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))
    await app.settle()

    expect(findAsk()).not.toBeNull()
    await held.release()
  })

  it('does not remove the key with no connection', async () => {
    kept = makeKey()
    const app = await open()
    await openKey(app, '[data-ai-key-remove]')
    find('[data-ai-key-remove]')!.click()
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())

    goOffline()
    await app.settle()

    expect(findAsk()!.querySelector<HTMLButtonElement>('[data-ai-key-remove-confirm]')!.disabled).toBe(true)
  })

  it('keeps focus in the panel when the question is cancelled with no connection', async () => {
    kept = makeKey()
    const app = await open()
    await openKey(app, '[data-ai-key-remove]')
    find('[data-ai-key-remove]')!.click()
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())
    goOffline()
    await app.settle()

    clickElement([...findAsk()!.querySelectorAll('button')].find((button) => readText(button) === 'Cancel')!)

    await vi.waitFor(() => expect(findAsk()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement?.matches('[data-panel-done]')).toBe(true))
  })

  it('says why a removal failed', async () => {
    kept = makeKey()
    const app = await open({ [`DELETE ${keyPath}`]: () => refuse('server-error', 500, 'Broken.') })

    await confirmRemoval(app)

    await expectToast('Broken.')
  })

  it.each([
    { name: 'a test', path: `POST ${keyPath}/test`, act: startTest },
    { name: 'a removal', path: `DELETE ${keyPath}`, act: confirmRemoval },
  ])('says why and takes the row away when $name finds the member no longer an owner', async ({ path, act }) => {
    kept = makeKey()
    const app = await open({ [path]: refuseForbidden })

    await act(app)

    await expectToast('Only an owner.')
    await vi.waitFor(() => expect(app.root.querySelector('[data-account-row="ai-key"]')).toBeNull())
  })

  it('reads the key again when its panel is opened', async () => {
    const app = await open()
    await vi.waitFor(() => expect(readRow(app)).toBe('None'))
    kept = makeKey()

    await openKey(app, '[data-ai-key-saved]')

    expect(readRow(app)).toBe('Anthropic')
  })

  it('reads the key and the usage again when the connection comes back', async () => {
    const app = await open()
    await vi.waitFor(() => expect(readRow(app)).toBe('None'))
    goOffline()
    await app.settle()
    kept = makeKey()

    goOnline()

    await vi.waitFor(() => expect(readRow(app)).toBe('Anthropic'))
    await vi.waitFor(() => expect(readUsage(app)).toBe('AI runs on this household’s own key.'))
  })

  it('keeps what is typed when the same key is read again', async () => {
    kept = makeKey()
    const app = await open()
    await startReplacing(app)
    await fill(app, 'model-api-key', typedKey)
    const reads = findRequests(app, 'GET', keyPath).length

    goOffline()
    await app.settle()
    goOnline()
    await vi.waitFor(() => expect(findRequests(app, 'GET', keyPath).length).toBeGreaterThan(reads))
    await app.settle()

    expect(findField('model-api-key').value).toBe(typedKey)
  })

  it.each([
    { name: 'gone', before: { hasKey: true }, after: { provider: 'Anthropic' as const, address: null, model: null } },
    { name: 'added', before: { hasKey: false }, after: { hasKey: true } },
  ])('asks for the key of a service again when a new read finds it $name', async ({ before, after }) => {
    kept = makeKey({ ...compatible, ...before })
    const app = await open()
    await startReplacing(app)

    goOffline()
    await app.settle()
    kept = makeKey({ ...compatible, ...after, savedAt: '2026-12-21T09:00:00Z' })
    goOnline()
    await vi.waitFor(() => expect(readRow(app)).toBe(after.provider ?? 'models.example.com'))
    await vi.waitFor(() => expect(findField('model-api-key').disabled).toBe(false))

    expect(findSave().disabled).toBe(true)
  })

  it('drops a test’s answer when a new read finds another key', async () => {
    kept = makeKey()
    const app = await open()
    await startTest(app)
    await vi.waitFor(() => expect(find('[data-ai-key-result]')).not.toBeNull())
    goOffline()
    await app.settle()
    kept = makeKey({ savedAt: '2026-12-21T09:00:00Z' })

    goOnline()

    await vi.waitFor(() => expect(find('[data-ai-key-result]')).toBeNull())
  })

  it('says the key could not be loaded, and reads it again on Try again', async () => {
    let broken = true
    kept = makeKey()
    const app = await open({ [`GET ${keyPath}`]: () => (broken ? refuse('server-error', 500, 'Broken.') : Response.json({ key: kept })) })
    await openKey(app, '[data-ai-key-retry]')
    expect(readText(find<HTMLElement>('[data-ai-key-load-failed]'))).toBe('Broken.')
    broken = false

    find('[data-ai-key-retry]')!.focus()
    find('[data-ai-key-retry]')!.click()

    await vi.waitFor(() => expect(readFocus()).toBe('data-ai-key-test'))
    expect(readRow(app)).toBe('Anthropic')
  })

  it('moves from the sheet itself to Test once Try again has loaded the key', async () => {
    stubViewport(375)
    let broken = true
    kept = makeKey()
    const app = await open({ [`GET ${keyPath}`]: () => (broken ? refuse('server-error', 500, 'Broken.') : Response.json({ key: kept })) })
    await openKey(app, '[data-ai-key-retry]')
    broken = false

    find('[data-ai-key-retry]')!.focus()
    find('[data-ai-key-retry]')!.click()

    await vi.waitFor(() => expect(readFocus()).toBe('data-ai-key-test'))
  })

  it('takes the row away when Try again finds the member no longer an owner', async () => {
    const app = await open({ [`GET ${keyPath}`]: refuseForbidden })
    role = 'Owner'
    await openKey(app, '[data-ai-key-retry]')

    find('[data-ai-key-retry]')!.click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-account-row="ai-key"]')).toBeNull())
  })

  it('drops a field’s refusal when the provider changes', async () => {
    const app = await open({ [`PUT ${keyPath}`]: () => refuse('model-key-invalid', 400, 'Bad key.', { field: 'key' }) })
    await startSaving(app)
    await vi.waitFor(() => expect(readPanel()).toContain('Bad key.'))

    await choose(app, 'Bedrock')

    expect(readPanel()).not.toContain('Bad key.')
  })
})
