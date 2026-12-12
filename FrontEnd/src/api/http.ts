import { createApiClient } from './client'

type TokenProvider = () => string | null
type UnauthorizedHandler = () => void
type ToastHandler = (message: string) => void

let tokenProvider: TokenProvider = () => null
let unauthorizedHandler: UnauthorizedHandler = () => {}
let toastHandler: ToastHandler = () => {}

/**
 * Connects the API client to the session. Called once at start-up by the auth store (F02),
 * so this module never depends on Pinia or the router.
 */
export function configureApiAuth(getToken: TokenProvider, onUnauthorized: UnauthorizedHandler) {
  tokenProvider = getToken
  unauthorizedHandler = onUnauthorized
}

/** Connects the API client to the app's toasts, so this module never depends on the toast library. */
export function configureApiToasts(onToast: ToastHandler) {
  toastHandler = onToast
}

/** The one API client the whole app uses. */
export const api = createApiClient({
  baseURL: import.meta.env.VITE_API_BASE_URL ?? '',
  getToken: () => tokenProvider(),
  onUnauthorized: () => unauthorizedHandler(),
  onToast: message => toastHandler(message),
})
