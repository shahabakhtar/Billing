import type { StatusTone } from '@/components/display/status'

/** One choice in a {@link FilterSelect}. */
export interface FilterOption<V extends string = string> {
  value: V
  label: string
  /** Optional status dot before the label (see StatusDot). */
  tone?: StatusTone
  /** How many rows have this value, when the API says; shown on the right. */
  count?: number
}

/** A filter a ListTable offers in its toolbar; its value lives in the URL under `key`. */
export interface ListFilter<V extends string = string> {
  key: string
  label: string
  options: FilterOption<V>[]
  /** Several values at once (MultiFilterSelect) instead of one (FilterSelect). */
  multiple?: boolean
  /** A range of days (DateRangePicker), kept as "2026-12-01..2026-12-31"; `options` is then empty. */
  dateRange?: boolean
}
