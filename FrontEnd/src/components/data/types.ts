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
