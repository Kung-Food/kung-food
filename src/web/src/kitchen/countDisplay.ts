import { type DisplayAmount, buildDisplayAmount } from './displayTypes'
import { type Rational, equals, roundToNearest, createRational, sign } from './rational'

const QUARTER = createRational(1n, 4n)
const HALF = createRational(1n, 2n)
const THREE_QUARTERS = createRational(3n, 4n)

/** Whole or half items, or exactly a quarter or three quarters of one, never zero for a nonzero amount. */
export function roundCount(count: Rational): DisplayAmount {
  let rounded = equals(count, QUARTER) || equals(count, THREE_QUARTERS) ? count : roundToNearest(count, HALF)
  if (sign(count) > 0 && sign(rounded) === 0) {
    rounded = QUARTER
  }
  return buildDisplayAmount(equals(rounded, count), { amount: rounded })
}
