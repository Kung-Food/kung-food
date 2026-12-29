import { describe, expect, it } from 'vitest'
import { formatDateInWords, formatTimeSince } from './dateWords'

describe('the date a recipe was cooked in words', () => {
  const today = '2026-12-10'

  it('says today and yesterday', () => {
    expect(formatTimeSince('2026-12-10', today)).toBe('today')
    expect(formatTimeSince('2026-12-09', today)).toBe('yesterday')
  })

  it('counts days, then weeks, then gives the date', () => {
    expect(formatTimeSince('2026-12-07', today)).toBe('3 days ago')
    expect(formatTimeSince('2026-11-19', today)).toBe('3 weeks ago')
    expect(formatTimeSince('2026-06-01', today)).toBe('on 1 June 2026')
  })

  it('writes a date out in full', () => {
    expect(formatDateInWords('2026-12-03')).toBe('3 December 2026')
  })

  it('reads a date after today as today', () => {
    expect(formatTimeSince('2026-12-11', today)).toBe('today')
  })
})
