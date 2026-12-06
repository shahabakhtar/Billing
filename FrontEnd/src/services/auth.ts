import { api } from '@/api/http'

/** The signed-in admin (`UserAuthResponse` on the server). */
export interface SessionUser {
  id: string
  firstName: string
  lastName: string
  fullName: string
  email: string
  roleId?: string | null
  roleName?: string | null
  defaultLoginPage: string
  color?: string
  permissions: string[]
}

/** `AuthResponse` on the server. */
export interface SignInResponse {
  token: string
  user: SessionUser
}

/** `GET /api/me`: the session as the server sees it now. */
export interface CurrentSession {
  id: string
  permissions: string[]
}

/**
 * POST /api/auth/system/login. A wrong password is a 401; a locked account is a 423 (see `lockReasonOf`).
 * `rememberMe` makes the token last 30 days instead of 1.
 */
export function signIn(email: string, password: string, rememberMe: boolean) {
  return api.post<SignInResponse>('/api/auth/system/login', { email: email.trim(), password, rememberMe })
}

/** POST /api/auth/logout — ends the current session on the server. */
export function signOut() {
  return api.post<unknown>('/api/auth/logout')
}

/** GET /api/me — confirms the token is still valid and returns the role's current permissions. */
export function getCurrentSession() {
  return api.get<CurrentSession>('/api/me')
}
