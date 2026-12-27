import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { bindOfflineAccount, changeOffline, clearOffline, getOfflineEpoch, readOffline, writeOffline } from './offlineStore'

beforeEach(async () => {
  await clearOffline()
})

afterEach(() => vi.restoreAllMocks())

/** Loads the store again, as another tab has it, and runs `act` on it while this tab reads a kept value. */
async function actInAnotherTabDuringRead(act: (tab: typeof import('./offlineStore')) => Promise<unknown>) {
  vi.resetModules()
  const tab = await import('./offlineStore')
  let acted: Promise<unknown> | undefined
  const get = IDBObjectStore.prototype.get
  vi.spyOn(IDBObjectStore.prototype, 'get').mockImplementation(function (this: IDBObjectStore, key) {
    acted ??= act(tab)
    return get.call(this, key)
  })
  return { waitForAct: () => acted }
}

describe('what is kept for offline use', () => {
  it('reads back what was written', async () => {
    await writeOffline('recipes:h1', [{ id: 'a' }])
    expect(await readOffline('recipes:h1')).toEqual([{ id: 'a' }])
    expect(await readOffline('recipes:other')).toBeUndefined()
  })

  it('is removed by clearing', async () => {
    await writeOffline('k', 1)
    await clearOffline()
    expect(await readOffline('k')).toBeUndefined()
  })

  it('ignores a write that began before a clear', async () => {
    const since = getOfflineEpoch()
    await clearOffline()
    await writeOffline('k', 1, since)
    expect(await readOffline('k')).toBeUndefined()
  })

  it('keeps a write that began before the same account was bound', async () => {
    await bindOfflineAccount('ann')
    const since = getOfflineEpoch()
    await bindOfflineAccount('ann')
    await writeOffline('k', 1, since)
    expect(await readOffline('k')).toBe(1)
  })

  it('keeps a write that began before the first account was bound', async () => {
    const since = getOfflineEpoch()
    await bindOfflineAccount('ann')
    await writeOffline('k', 1, since)
    expect(await readOffline('k')).toBe(1)
  })

  it('keeps the data of the same account and removes it for another', async () => {
    await bindOfflineAccount('ann')
    await writeOffline('k', 'ann data')
    await bindOfflineAccount('ann')
    expect(await readOffline('k')).toBe('ann data')
    await bindOfflineAccount('bob')
    expect(await readOffline('k')).toBeUndefined()
  })

  it('changes what is kept, and keeps nothing where nothing was', async () => {
    await writeOffline('k', 1)
    await changeOffline<number>('k', (kept) => kept + 1)
    await changeOffline<number>('other', () => 1)
    expect(await readOffline('k')).toBe(2)
    expect(await readOffline('other')).toBeUndefined()
  })

  it('ignores a change that began before a clear', async () => {
    const since = getOfflineEpoch()
    await clearOffline()
    await writeOffline('k', 1)
    await changeOffline<number>('k', (kept) => kept + 1, since)
    expect(await readOffline('k')).toBe(1)
  })

  it('does not undo what another tab writes during a change', async () => {
    await writeOffline('k', 'old')
    const { waitForAct } = await actInAnotherTabDuringRead((tab) => tab.writeOffline('k', 'newer'))
    await changeOffline<string>('k', (kept) => `${kept}, changed`)
    await waitForAct()
    expect(await readOffline('k')).toBe('newer')
  })

  it('keeps nothing when another tab clears during a change', async () => {
    await writeOffline('k', 'old')
    const { waitForAct } = await actInAnotherTabDuringRead((tab) => tab.clearOffline())
    await changeOffline<string>('k', (kept) => `${kept}, changed`)
    await waitForAct()
    expect(await readOffline('k')).toBeUndefined()
  })
})
