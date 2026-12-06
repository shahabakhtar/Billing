/**
 * Date and time display for the whole portal. Every function takes what the API sends (an ISO string),
 * a Date or a timestamp, shows it in the browser's time zone, and returns an empty-value dash for
 * null, undefined or anything it cannot read, so callers never print "Invalid Date".
 */

export type DateInput = Date | string | number | null | undefined

/** Shown in place of a missing or unreadable date. */
export const EMPTY = '—'

const LOCALE = 'en-GB'

const formats = {
  date: new Intl.DateTimeFormat(LOCALE, { day: 'numeric', month: 'short', year: 'numeric' }),
  longDate: new Intl.DateTimeFormat(LOCALE, { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }),
  time: new Intl.DateTimeFormat(LOCALE, { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }),
}

/** A valid Date, or null when the input is missing or unreadable. */
export function toDate(value: DateInput): Date | null {
  if (value === null || value === undefined || value === '')
    return null
  const date = value instanceof Date ? value : new Date(value)
  return Number.isNaN(date.getTime()) ? null : date
}

/** "3 Dec 2026" */
export function formatDate(value: DateInput): string {
  const date = toDate(value)
  return date ? formats.date.format(date) : EMPTY
}

/** "Sunday, 6 December 2026" */
export function formatLongDate(value: DateInput): string {
  const date = toDate(value)
  return date ? formats.longDate.format(date) : EMPTY
}

/** "21:40" (24-hour) */
export function formatTime(value: DateInput): string {
  const date = toDate(value)
  return date ? formats.time.format(date) : EMPTY
}

/** "3 Dec 2026, 21:40" */
export function formatDateTime(value: DateInput): string {
  const date = toDate(value)
  return date ? `${formats.date.format(date)}, ${formats.time.format(date)}` : EMPTY
}

/** Whole calendar days from `value` to `now` in local time: 0 today, 1 yesterday, -1 tomorrow. */
export function daysAgo(value: Date, now: Date = new Date()): number {
  const day = (date: Date) => new Date(date.getFullYear(), date.getMonth(), date.getDate()).getTime()
  return Math.round((day(now) - day(value)) / 86_400_000)
}

/**
 * For recent events, where the day matters more than the date: "Today, 21:40", "Yesterday, 17:05",
 * otherwise "3 Dec 2026".
 */
export function formatRecent(value: DateInput, now: Date = new Date()): string {
  const date = toDate(value)
  if (!date)
    return EMPTY
  const days = daysAgo(date, now)
  if (days === 0)
    return `Today, ${formats.time.format(date)}`
  if (days === 1)
    return `Yesterday, ${formats.time.format(date)}`
  return formats.date.format(date)
}
