import { describe, expect, it } from 'vitest'
import { createRational } from '@/kitchen'
import { formatFactor, formatMultiplier, formatServingsInput } from './servings'

describe('formatFactor', () => {
  it.each([
    [3n, 2n, '1½×'],
    [3n, 4n, '¾×'],
    [2n, 3n, '⅔×'],
    [2n, 1n, '2×'],
    [23n, 15n, 'about 1½× (23/15)'],
    [99n, 98n, 'about 1× (99/98)'],
    [100n, 99n, 'about 1×'],
    [99n, 100n, 'about 1×'],
    [200000000n, 136077711n, 'about 1½×'],
  ])('says %s/%s as %s', (n, d, words) => {
    expect(formatFactor(createRational(n, d))).toBe(words)
  })
})

describe('formatServingsInput', () => {
  it.each([
    [1n, 4n, '0.25'],
    [1n, 3n, '0.333'],
    [2n, 3n, '0.667'],
    [7n, 8n, '0.875'],
    [3n, 4n, '0.75'],
    [5n, 2n, '2.5'],
    [6n, 1n, '6'],
  ])('writes %s/%s as %s', (n, d, text) => {
    expect(formatServingsInput(createRational(n, d))).toBe(text)
  })
})

describe('formatMultiplier', () => {
  it.each([
    [1n, 4n, '¼×'],
    [1n, 3n, '⅓×'],
    [2n, 3n, '⅔×'],
    [3n, 4n, '¾×'],
    [1n, 1n, '1×'],
    [3n, 2n, '1½×'],
    [10n, 1n, '10×'],
  ])('says %s/%s as %s', (n, d, words) => {
    expect(formatMultiplier(createRational(n, d))).toBe(words)
  })
})
