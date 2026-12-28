import { parseOrderFromAddress, type ListOrder } from './recipeOrder'

const key = 'kf-recipe-sort'

export function readKeptOrder(): ListOrder | null {
  try {
    return parseOrderFromAddress(localStorage.getItem(key))
  } catch {
    return null
  }
}

/** Remembers the order for the next visit; none, or Name A–Z, forgets it. */
export function keepOrder(order: ListOrder | null) {
  try {
    if (order && order !== 'name') localStorage.setItem(key, order)
    else localStorage.removeItem(key)
  } catch {
    // The choice then lasts only as long as the address.
  }
}
