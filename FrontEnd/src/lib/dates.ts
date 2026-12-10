import type { DateValue } from '@internationalized/date'
import { CalendarDate } from '@internationalized/date'

/**
 * Helpers behind the date fields. Days are local calendar days; a date-only value travels as 'YYYY-MM-DD'
 * (what the API's DateOnly expects), a date with time as an ISO string in UTC.
 */

export type DateRangeValue = { from: string, to: string }

export type DateShortcut = 'today' | 'currentWeek' | 'lastWeek' | 'currentMonth' | 'lastMonth' | 'currentYear' | 'lastYear'

const pad = (value: number) => String(value).padStart(2, '0')

/** Local midnight of the day. */
export function startOfDay(date: Date): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate())
}

export function addDays(date: Date, days: number): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate() + days)
}

export function sameDay(a: Date, b: Date): boolean {
  return startOfDay(a).getTime() === startOfDay(b).getTime()
}

/** Days from `from` to `to`, both counted: the same day is 1. */
export function inclusiveDays(from: Date, to: Date): number {
  const utc = (date: Date) => Date.UTC(date.getFullYear(), date.getMonth(), date.getDate())
  return Math.abs(Math.round((utc(to) - utc(from)) / 86_400_000)) + 1
}

/** '2026-12-10' */
export function toDateOnly(date: Date): string {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

/** '2026-12-10' as local midnight; an ISO date-time as that moment. Null when unreadable. */
export function parseDateValue(value: string | Date | null | undefined): Date | null {
  if (!value) return null
  if (value instanceof Date) return Number.isNaN(value.getTime()) ? null : new Date(value)
  const dateOnly = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value)
  const date = dateOnly ? new Date(Number(dateOnly[1]), Number(dateOnly[2]) - 1, Number(dateOnly[3])) : new Date(value)
  return Number.isNaN(date.getTime()) ? null : date
}

/** '10/12/2026', or '10/12/2026 18:00' with the time. */
export function formatTyped(date: Date, withTime = false): string {
  const day = `${pad(date.getDate())}/${pad(date.getMonth() + 1)}/${date.getFullYear()}`
  return withTime ? `${day} ${pad(date.getHours())}:${pad(date.getMinutes())}` : day
}

/**
 * Reads what was typed: 'DD/MM/YYYY', or with time 'DD/MM/YYYY HH:mm' (a missing time means 00:00).
 * Null when it is not a real date, such as 31/02/2026.
 */
export function parseTyped(text: string, withTime = false): Date | null {
  const match = /^(\d{1,2})\/(\d{1,2})\/(\d{4})(?:\s+(\d{1,2}):(\d{2}))?$/.exec(text.trim())
  if (!match) return null
  const [, d, m, y, h, min] = match
  if (!withTime && h !== undefined) return null
  const hours = Number(h ?? 0)
  const minutes = Number(min ?? 0)
  if (hours > 23 || minutes > 59) return null
  const date = new Date(Number(y), Number(m) - 1, Number(d), hours, minutes)
  return date.getDate() === Number(d) && date.getMonth() === Number(m) - 1 ? date : null
}

export function toCalendarDate(date: Date): CalendarDate {
  return new CalendarDate(date.getFullYear(), date.getMonth() + 1, date.getDate())
}

export function fromCalendarDate(value: DateValue): Date {
  return new Date(value.year, value.month - 1, value.day)
}

/** The days a shortcut covers, counted from `now`. Weeks start on Monday. */
export function shortcutRange(shortcut: DateShortcut, now: Date = new Date()): [Date, Date] {
  const today = startOfDay(now)
  const year = today.getFullYear()
  const month = today.getMonth()
  const weekStart = addDays(today, -((today.getDay() + 6) % 7))
  switch (shortcut) {
    case 'today': return [today, today]
    case 'currentWeek': return [weekStart, addDays(weekStart, 6)]
    case 'lastWeek': return [addDays(weekStart, -7), addDays(weekStart, -1)]
    case 'currentMonth': return [new Date(year, month, 1), new Date(year, month + 1, 0)]
    case 'lastMonth': return [new Date(year, month - 1, 1), new Date(year, month, 0)]
    case 'currentYear': return [new Date(year, 0, 1), new Date(year, 11, 31)]
    case 'lastYear': return [new Date(year - 1, 0, 1), new Date(year - 1, 11, 31)]
  }
}

/**
 * Keeps a range inside the limits: the end is pulled back to `maxDate`, and a range longer than `maxDays`
 * is shortened from its end. Null when nothing of it is left (it starts after `maxDate`).
 */
export function clampRange(from: Date, to: Date, limits: { maxDate?: Date | null, maxDays?: number | null }): [Date, Date] | null {
  const start = startOfDay(from <= to ? from : to)
  let end = startOfDay(from <= to ? to : from)
  const max = limits.maxDate ? startOfDay(limits.maxDate) : null
  if (max && start > max) return null
  if (max && end > max) end = max
  if (limits.maxDays && limits.maxDays > 0 && inclusiveDays(start, end) > limits.maxDays)
    end = addDays(start, limits.maxDays - 1)
  return [start, end]
}
