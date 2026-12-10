import { describe, expect, it } from 'vitest'
import { daysAgo, EMPTY, formatDate, formatDateTime, formatLongDate, formatRecent, formatTime, toDate } from './format'

const evening = new Date(2026, 11, 6, 21, 40)

describe('toDate', () => {
  it('accepts an ISO string, a Date or a timestamp', () => {
    expect(toDate(evening.toISOString())?.getTime()).toBe(evening.getTime())
    expect(toDate(evening)).toBe(evening)
    expect(toDate(evening.getTime())?.getTime()).toBe(evening.getTime())
  })

  it('returns null for missing or unreadable values', () => {
    expect(toDate(null)).toBeNull()
    expect(toDate(undefined)).toBeNull()
    expect(toDate('')).toBeNull()
    expect(toDate('not a date')).toBeNull()
  })
})

describe('fixed formats', () => {
  it('formats dates and times', () => {
    expect(formatDate(evening)).toBe('6 Dec 2026')
    expect(formatLongDate(evening)).toBe('Sunday, 6 December 2026')
    expect(formatTime(evening)).toBe('21:40')
    expect(formatDateTime(evening)).toBe('6 Dec 2026, 21:40')
  })

  it('shows a dash instead of an unreadable date', () => {
    for (const format of [formatDate, formatLongDate, formatTime, formatDateTime])
      expect(format(null)).toBe(EMPTY)
  })
})

describe('formatRecent', () => {
  const now = new Date(2026, 11, 6, 22, 0)

  it('says Today or Yesterday with the time', () => {
    expect(formatRecent(new Date(2026, 11, 6, 21, 40).toISOString(), now)).toBe('Today, 21:40')
    expect(formatRecent(new Date(2026, 11, 5, 17, 5).toISOString(), now)).toBe('Yesterday, 17:05')
  })

  it('shows the date for anything older', () => {
    expect(formatRecent(new Date(2026, 11, 3, 8, 0).toISOString(), now)).toBe('3 Dec 2026')
  })

  it('shows a dash for a value it cannot read', () => {
    expect(formatRecent('not a date', now)).toBe(EMPTY)
  })
})

describe('daysAgo', () => {
  it('counts calendar days, not 24-hour periods', () => {
    expect(daysAgo(new Date(2026, 11, 5, 23, 59), new Date(2026, 11, 6, 0, 1))).toBe(1)
    expect(daysAgo(new Date(2026, 11, 7, 9, 0), new Date(2026, 11, 6, 9, 0))).toBe(-1)
  })
})
