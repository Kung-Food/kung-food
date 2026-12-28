import { parseOrderFromAddress, type ListOrder } from './recipeOrder'

const key = 'kf-recipe-sort'

export function readKeptOrder(): ListOrder | null {
  try {
    return parseOrderFromAddress(localStorage.getItem(key))
  } catch {
    return null
  }
}

/** Remembers the order for the next visit; null forgets it. */
export function keepOrder(order: ListOrder | null) {
  try {
    localStorage.removeItem(key)
    if (order) localStorage.setItem(key, order)
  } catch {
    // The choice then lasts only until the list is left.
  }
}
