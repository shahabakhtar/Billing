import { api } from '@/api/http'

/** GET /health — answers when the API is up. Needs no sign-in. */
export function checkHealth() {
  return api.get<string>('/health')
}
