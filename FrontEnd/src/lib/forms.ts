import { nextTick } from 'vue'
import { ApiError, isFieldError } from '@/api/errors'

const FALLBACK = 'Something went wrong. Please try again.'

const focusable = 'input:not([disabled]), select:not([disabled]), textarea:not([disabled]), button:not([disabled]), [tabindex]:not([tabindex="-1"])'

/**
 * After the errors render, scrolls the first invalid field in `root` to the middle of the screen and focuses it.
 * An invalid group (such as a fieldset of radios) hands focus to its first control. Answers whether it found one.
 */
export async function focusFirstError(root: ParentNode | null | undefined = document): Promise<boolean> {
  await nextTick()
  const invalid = root?.querySelector<HTMLElement>('[aria-invalid="true"]')
  if (!invalid) return false
  const target = invalid.matches(focusable) ? invalid : invalid.querySelector<HTMLElement>(focusable) ?? invalid
  target.scrollIntoView?.({ block: 'center', behavior: 'smooth' })
  target.focus({ preventScroll: true })
  return true
}

/**
 * The field errors of a refused save, by field name: `{ code: 'A coupon with this code already exists' }`.
 * The server names fields as C# properties (`Code`, `Lines[0].Amount`); they come back as the JSON names
 * (`code`, `lines[0].amount`). Errors without a field, and anything that is not an ApiError, give nothing.
 */
export function fieldErrors(failure: unknown): Record<string, string> {
  const found: Record<string, string> = {}
  if (!(failure instanceof ApiError)) return found
  for (const item of failure.errors) {
    if (!isFieldError(item) || !item.message) continue
    found[fieldName(item.key)] ??= item.message
  }
  return found
}

/**
 * The message a page shows itself for a failed call, or null when there is none to show. Errors the HTTP layer
 * toasted are not repeated, and neither are field errors for the fields in `fieldsShown` (names as from
 * fieldErrors), which the page puts on those fields. A field error for any other field comes here, so no error
 * goes unseen. A failure that is not an ApiError gives `fallback`.
 */
export function pageError(failure: unknown, fallback = FALLBACK, fieldsShown: readonly string[] = []): string | null {
  if (!(failure instanceof ApiError)) return fallback
  if (failure.status === 401) return null
  const forPage = failure.errors.find(item => item.message && (isFieldError(item)
    ? !fieldsShown.includes(fieldName(item.key))
    : item.showToast === false))
  return forPage?.message ?? null
}

function fieldName(key: unknown) {
  return String(key).split('.').map(camelCase).join('.')
}

// Same rule as System.Text.Json's camelCase: the leading capitals are lowered, except the one that starts a word.
function camelCase(part: string) {
  let capitals = 0
  while (capitals < part.length && part[capitals]! >= 'A' && part[capitals]! <= 'Z') capitals++
  if (capitals <= 1 || capitals === part.length) return part.slice(0, capitals).toLowerCase() + part.slice(capitals)
  return part.slice(0, capitals - 1).toLowerCase() + part.slice(capitals - 1)
}
