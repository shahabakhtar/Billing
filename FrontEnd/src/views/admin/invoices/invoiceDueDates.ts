import { addDays, parseDateValue, toDateOnly } from '@/lib/date/calendar'

/** The date-only value `days` after `date`. */
export const dueDateAfter = (date: string, days: number) => toDateOnly(addDays(parseDateValue(date)!, days))

/** Whole days from one date-only value to a later one. */
export const daysBetween = (from: string, to: string) =>
  Math.round((parseDateValue(to)!.getTime() - parseDateValue(from)!.getTime()) / 86_400_000)

/** How many days the due date can still move without passing `latest`, at most 7. */
export const daysLeft = (dueOn: string, latest: string) => Math.min(7, Math.max(0, daysBetween(dueOn, latest)))
