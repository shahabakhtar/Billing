import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { ApiError } from '@/api/errors'
import { initials as initialsOf } from '@/lib/format'
import { getCurrentSession, type SessionUser, signIn, signOut } from '@/services/auth'

export type { SessionUser } from '@/services/auth'

interface StoredSession {
  token: string
  user: SessionUser
}

const STORAGE_KEY = 'billing.session'

/**
 * "Keep me signed in" keeps the session in localStorage (survives closing the browser);
 * otherwise it lives in sessionStorage and ends with the tab.
 */
function readStored(): { session: StoredSession, remember: boolean } | null {
  for (const [storage, remember] of [[localStorage, true], [sessionStorage, false]] as const) {
    const raw = storage.getItem(STORAGE_KEY)
    if (!raw)
      continue
    try {
      const session = JSON.parse(raw) as StoredSession
      if (session?.token && session.user)
        return { session, remember }
    }
    catch {
      storage.removeItem(STORAGE_KEY)
    }
  }
  return null
}

export const useAuthStore = defineStore('auth', () => {
  const token = ref<string | null>(null)
  const user = ref<SessionUser | null>(null)
  const remember = ref(false)

  const isAuthenticated = computed(() => Boolean(token.value && user.value))
  const permissions = computed(() => new Set(user.value?.permissions ?? []))
  const initials = computed(() => {
    const u = user.value
    return u ? initialsOf(u.firstName, u.lastName) || initialsOf(u.fullName) || initialsOf(u.email) : ''
  })

  function can(permission: string) {
    return permissions.value.has(permission)
  }

  function persist() {
    localStorage.removeItem(STORAGE_KEY)
    sessionStorage.removeItem(STORAGE_KEY)
    if (!token.value || !user.value)
      return
    const storage = remember.value ? localStorage : sessionStorage
    storage.setItem(STORAGE_KEY, JSON.stringify({ token: token.value, user: user.value } satisfies StoredSession))
  }

  /** Loads a saved session at start-up. Does not call the API. */
  function restore() {
    const stored = readStored()
    if (!stored)
      return
    token.value = stored.session.token
    user.value = stored.session.user
    remember.value = stored.remember
  }

  /** Forgets the session locally (no API call). */
  function clear() {
    token.value = null
    user.value = null
    remember.value = false
    persist()
  }

  async function login(email: string, password: string, rememberMe: boolean) {
    const response = await signIn(email, password, rememberMe)
    token.value = response.token
    user.value = { ...response.user, permissions: response.user.permissions ?? [] }
    remember.value = rememberMe
    persist()
    return user.value
  }

  /** Ends the session on the server too. Always signs out locally, even if the server call fails. */
  async function logout() {
    try {
      if (token.value)
        await signOut()
    }
    catch {
      // The token may already be expired or revoked; the local sign-out below is what matters.
    }
    finally {
      clear()
    }
  }

  /**
   * Confirms a restored session with the server and refreshes permissions.
   * A 401 is handled by the API client's unauthorized handler.
   */
  async function verify() {
    if (!token.value || !user.value)
      return
    try {
      const me = await getCurrentSession()
      if (user.value) {
        user.value = { ...user.value, permissions: me.permissions ?? [] }
        persist()
      }
    }
    catch (error) {
      if (error instanceof ApiError && error.status === 401)
        clear()
    }
  }

  return { token, user, remember, isAuthenticated, initials, can, restore, clear, login, logout, verify }
})
