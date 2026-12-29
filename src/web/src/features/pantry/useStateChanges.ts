import { shallowReactive } from 'vue'
import type { PantryStockDetail, PantryStockUpdate, StockState } from '@/api'
import { useAppToast } from '@/ui/useAppToast'
import { usePantry } from './usePantry'

/** The states chosen for stocks: shown at once, sent in order for each stock, and offered back with Undo. `sendInOrder` puts any other change of a stock in the same line. */
export function useStateChanges() {
  const { pantry, trySetState, tryRestore } = usePantry()
  const toast = useAppToast()
  const sending = shallowReactive(new Map<string, { to: StockState }>())
  const last = new Map<string, Promise<unknown>>()

  const findStock = (stockId: string) => pantry.value?.locations.flatMap((location) => location.stock).find((stock) => stock.id === stockId)

  /** The state a row shows: the one chosen, until the server has answered for it. */
  const readState = (stock: PantryStockDetail) => sending.get(stock.id)?.to ?? stock.state

  function sendInOrder<T>(stockId: string, send: () => Promise<T>): Promise<T> {
    const before = last.get(stockId)
    const mine = before ? before.then(send) : send()
    last.set(stockId, mine)
    return mine
  }

  function choose(stockId: string, to: StockState) {
    const stock = findStock(stockId)
    if (!stock || readState(stock) === to) return
    const chosen = { to }
    sending.set(stockId, chosen)
    void sendInOrder(stockId, async () => {
      // Read at its turn: what was chosen before it may have been refused.
      const saved = findStock(stockId)
      if (!saved) return null
      const began: PantryStockUpdate = { stockId, state: saved.state, amount: saved.amount ?? null, useBy: saved.useBy ?? null }
      return { began, failure: await trySetState(stockId, to) }
    }).then((sent) => {
      if (sending.get(stockId) === chosen) sending.delete(stockId)
      if (!sent) return
      if (sent.failure) toast.fail(sent.failure)
      else toast.offerUndo(`${stock.name}: ${to}.`, () => sendInOrder(stockId, () => tryRestore(sent.began)))
    })
  }

  return { readState, choose, sendInOrder }
}
