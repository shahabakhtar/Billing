import type { RouteLocationNormalized, RouteLocationRaw } from 'vue-router'

declare module 'vue-router' {
  interface RouteMeta {
    title?: string
    /** Breadcrumb parent, e.g. "Administration". */
    section?: string
    requiresAuth?: boolean
    /** Only for signed-out visitors (the sign-in page). */
    guestOnly?: boolean
    /** Permission name the admin needs to open the page. */
    permission?: string
  }
}

export interface GuardSession {
  isAuthenticated: boolean
  can: (permission: string) => boolean
  homePath: string
}

/**
 * Accepts only paths inside this app (`/admin/invoices?page=2`), never another site
 * (`//evil.example`, `https://…`), so a crafted sign-in link can't send admins elsewhere.
 */
export function safeRedirect(value: unknown): string | null {
  if (typeof value !== 'string')
    return null
  if (!value.startsWith('/') || value.startsWith('//') || value.includes('\\'))
    return null
  return value
}

/** Where a navigation may go, given the session. `true` lets it through. */
export function decideNavigation(to: Pick<RouteLocationNormalized, 'meta' | 'fullPath' | 'matched'>, session: GuardSession): true | RouteLocationRaw {
  const requiresAuth = to.matched.some(record => record.meta.requiresAuth)

  if (to.meta.guestOnly && session.isAuthenticated)
    return session.homePath

  if (requiresAuth && !session.isAuthenticated)
    return { name: 'login', query: to.fullPath === '/admin' ? {} : { redirect: to.fullPath } }

  if (to.meta.permission && !session.can(to.meta.permission))
    return { name: 'overview', query: { denied: to.meta.title ?? '1' } }

  return true
}
