import { createApiClient } from '@/lib/api'

type TokenProvider = () => string | null
type UnauthorizedHandler = () => void

let tokenProvider: TokenProvider = () => null
let unauthorizedHandler: UnauthorizedHandler = () => {}

/**
 * Connects the API client to the session. Called once at start-up by the auth store (F02),
 * so this module never depends on Pinia or the router.
 */
export function configureApiAuth(getToken: TokenProvider, onUnauthorized: UnauthorizedHandler) {
  tokenProvider = getToken
  unauthorizedHandler = onUnauthorized
}

/** The one API client the whole app uses. */
export const api = createApiClient({
  baseURL: import.meta.env.VITE_API_BASE_URL ?? '',
  getToken: () => tokenProvider(),
  onUnauthorized: () => unauthorizedHandler(),
})
