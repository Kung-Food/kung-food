import { ApiProblem } from '@/api'
import { getOfflineEpoch, readOffline, writeOffline } from '@/features/offline/offlineStore'

export interface LoadedCopy<T> {
  data: T
  fromCache: boolean
}

/** Whether a failed read may fall back to the saved copy: not after a client error. */
export const mayUseSavedCopy = (error: unknown) => !(error instanceof ApiProblem && error.status < 500)

/** Reads from the server and keeps the answer on this device; when the server cannot be reached or fails, the kept copy. */
export async function loadFreshOrSaved<T>(key: string, fetch: () => Promise<T>): Promise<LoadedCopy<T>> {
  const since = getOfflineEpoch()
  try {
    const data = await fetch()
    await writeOffline(key, data, since)
    return { data, fromCache: false }
  } catch (error) {
    const saved = mayUseSavedCopy(error) ? await readOffline<T>(key) : undefined
    if (saved === undefined) throw error
    return { data: saved, fromCache: true }
  }
}
