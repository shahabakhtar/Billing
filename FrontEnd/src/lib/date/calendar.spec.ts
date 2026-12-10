import { describe, expect, it } from 'vitest'
import { clampRange, formatTyped, inclusiveDays, parseDateValue, parseTyped, shortcutRange, toDateOnly } from './calendar'

const day = (y: number, m: number, d: number) => new Date(y, m - 1, d)

describe('typed dates', () => {
  it('reads DD/MM/YYYY and refuses dates that do not exist', () => {
    expect(parseTyped('10/12/2026')).toEqual(day(2026, 12, 10))
    expect(parseTyped(' 1/2/2026 ')).toEqual(day(2026, 2, 1))
    expect(parseTyped('31/02/2026')).toBeNull()
    expect(parseTyped('12/31/2026')).toBeNull()
    expect(parseTyped('2026-12-10')).toBeNull()
    expect(parseTyped('10/12/2026 18:00')).toBeNull()
  })

  it('reads a time when one is allowed', () => {
    expect(parseTyped('10/12/2026 18:05', true)).toEqual(new Date(2026, 11, 10, 18, 5))
    expect(parseTyped('10/12/2026', true)).toEqual(day(2026, 12, 10))
    expect(parseTyped('10/12/2026 24:00', true)).toBeNull()
  })

  it('writes dates back in the same shape', () => {
    expect(formatTyped(new Date(2026, 0, 5, 7, 3))).toBe('05/01/2026')
    expect(formatTyped(new Date(2026, 0, 5, 7, 3), true)).toBe('05/01/2026 07:03')
    expect(toDateOnly(day(2026, 1, 5))).toBe('2026-01-05')
  })

  it('reads a date-only value as local midnight', () => {
    expect(parseDateValue('2026-12-10')).toEqual(day(2026, 12, 10))
    expect(parseDateValue('nonsense')).toBeNull()
    expect(parseDateValue(null)).toBeNull()
  })
})

describe('ranges', () => {
  const now = new Date(2026, 11, 10, 15, 0)

  it('works out each shortcut, with weeks starting on Monday', () => {
    expect(shortcutRange('today', now)).toEqual([day(2026, 12, 10), day(2026, 12, 10)])
    expect(shortcutRange('currentWeek', now)).toEqual([day(2026, 12, 7), day(2026, 12, 13)])
    expect(shortcutRange('lastWeek', now)).toEqual([day(2026, 11, 30), day(2026, 12, 6)])
    expect(shortcutRange('currentMonth', now)).toEqual([day(2026, 12, 1), day(2026, 12, 31)])
    expect(shortcutRange('lastMonth', now)).toEqual([day(2026, 11, 1), day(2026, 11, 30)])
    expect(shortcutRange('currentYear', now)).toEqual([day(2026, 1, 1), day(2026, 12, 31)])
    expect(shortcutRange('lastYear', now)).toEqual([day(2025, 1, 1), day(2025, 12, 31)])
  })

  it('a Sunday belongs to the week that started the Monday before', () => {
    expect(shortcutRange('currentWeek', day(2026, 12, 13))).toEqual([day(2026, 12, 7), day(2026, 12, 13)])
  })

  it('keeps a range inside the latest day and the day limit', () => {
    expect(clampRange(day(2026, 12, 1), day(2026, 12, 31), { maxDate: day(2026, 12, 10) })).toEqual([day(2026, 12, 1), day(2026, 12, 10)])
    expect(clampRange(day(2026, 12, 31), day(2026, 12, 1), { maxDays: 7 })).toEqual([day(2026, 12, 1), day(2026, 12, 7)])
    expect(clampRange(day(2026, 12, 11), day(2026, 12, 12), { maxDate: day(2026, 12, 10) })).toBeNull()
    expect(inclusiveDays(day(2026, 12, 1), day(2026, 12, 1))).toBe(1)
  })
})
