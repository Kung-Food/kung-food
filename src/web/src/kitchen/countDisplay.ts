import { type DisplayAmount, buildDisplayAmount } from './displayTypes'
import { type Rational, ONE, add, compare, equals, roundToNearest, createRational, sign } from './rational'

const HALF = createRational(1n, 2n)
const PARTS_OF_ONE = [
  createRational(1n, 8n),
  createRational(1n, 4n),
  createRational(1n, 3n),
  createRational(3n, 8n),
  HALF,
  createRational(5n, 8n),
  createRational(2n, 3n),
  createRational(3n, 4n),
  createRational(7n, 8n),
  ONE,
]

/** The eighth or third nearest a count between zero and one; halfway rounds up. */
const roundToPartOfOne = (count: Rational): Rational =>
  PARTS_OF_ONE.reduce((nearest, part) => (compare(add(count, count), add(nearest, part)) >= 0 ? part : nearest))

/** The nearest eighth or third under one, the nearest half from one, never zero for a nonzero amount. */
export function roundCount(count: Rational): DisplayAmount {
  const rounded = sign(count) > 0 && compare(count, ONE) < 0 ? roundToPartOfOne(count) : roundToNearest(count, HALF)
  return buildDisplayAmount(equals(rounded, count), { amount: rounded })
}
