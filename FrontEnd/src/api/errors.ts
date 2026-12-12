import type { APIResponse, ApiErrorItem } from './types'
import { isAxiosError } from 'axios'

export type { ApiErrorItem } from './types'

const FALLBACK_MESSAGE = 'Something went wrong. Please try again.'

/** A failed API call, with the server's message ready to show to the user. */
export class ApiError extends Error {
  readonly status: number
  readonly title: string
  readonly errors: ApiErrorItem[]
  readonly showToast: boolean

  constructor(status: number, title: string, message: string, errors: ApiErrorItem[] = [], showToast = true) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.title = title
    this.errors = errors
    this.showToast = showToast
  }
}

/** Builds an {@link ApiError} from a response body in the API's `{ success, errors }` shape. */
export function errorFromResponse(status: number, statusText: string | undefined, data: unknown): ApiError {
  const body = data as Partial<APIResponse<unknown>> | undefined
  const errors = Array.isArray(body?.errors) ? body.errors : []
  const first = errors[0]
  return new ApiError(
    status,
    first?.title || statusText || 'Request failed',
    first?.message || FALLBACK_MESSAGE,
    errors,
    first?.showToast ?? true,
  )
}

/** Turns any failure (HTTP error, network error, `success: false`) into an {@link ApiError}. */
export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError)
    return error

  if (isAxiosError(error)) {
    if (!error.response)
      return new ApiError(0, 'Network error', 'The server could not be reached. Check your connection.')

    return errorFromResponse(error.response.status, error.response.statusText, error.response.data)
  }

  return new ApiError(0, 'Unexpected error', error instanceof Error ? error.message : FALLBACK_MESSAGE)
}

/** An error that belongs to one form field. It is shown on that field, never as a toast. */
export function isFieldError(item: ApiErrorItem) {
  return item.key !== undefined && item.key !== null && item.key !== ''
}

/**
 * What the HTTP layer shows as toasts: errors without a field that ask for one. A 401 shows none here,
 * because the session-ended toast covers it. A failure with no error list (network, unexpected 500) is toasted.
 */
export function toastMessages(error: ApiError): string[] {
  if (error.status === 401) return []
  if (!error.errors.length) return error.showToast ? [error.message] : []
  return error.errors
    .filter(item => !isFieldError(item) && item.showToast !== false && item.message)
    .map(item => item.message!)
}
