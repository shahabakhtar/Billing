import type { RouteLocationNormalized } from 'vue-router'
import { describe, expect, it } from 'vitest'
import { decideNavigation, type GuardSession, safeRedirect } from './guards'

type Target = Pick<RouteLocationNormalized, 'meta' | 'fullPath' | 'matched'>

function target(fullPath: string, meta: RouteLocationNormalized['meta'] = {}, parentRequiresAuth = true): Target {
  return {
    fullPath,
    meta,
    matched: [{ meta: { requiresAuth: parentRequiresAuth } }, { meta }] as unknown as Target['matched'],
  }
}

const signedOut: GuardSession = { isAuthenticated: false, can: () => false, homePath: '/admin' }
const signedIn = (permissions: string[] = []): GuardSession => ({
  isAuthenticated: true,
  can: p => permissions.includes(p),
  homePath: '/admin',
})

describe('decideNavigation', () => {
  it('sends signed-out visitors to sign in and remembers where they were going', () => {
    expect(decideNavigation(target('/admin/invoices?page=2'), signedOut))
      .toEqual({ name: 'login', query: { redirect: '/admin/invoices?page=2' } })
  })

  it('does not add a redirect for the start page', () => {
    expect(decideNavigation(target('/admin'), signedOut)).toEqual({ name: 'login', query: {} })
  })

  it('sends signed-in admins away from the sign-in page', () => {
    expect(decideNavigation(target('/login', { guestOnly: true }, false), signedIn())).toBe('/admin')
  })

  it('lets signed-out visitors open the sign-in page', () => {
    expect(decideNavigation(target('/login', { guestOnly: true }, false), signedOut)).toBe(true)
  })

  it('blocks pages the role has no permission for', () => {
    const to = target('/admin/users', { title: 'Admin users', permission: 'read_users' })
    expect(decideNavigation(to, signedIn(['read_plans'])))
      .toEqual({ name: 'overview', query: { denied: 'Admin users' } })
  })

  it('opens pages the role has permission for', () => {
    const to = target('/admin/users', { title: 'Admin users', permission: 'read_users' })
    expect(decideNavigation(to, signedIn(['read_users']))).toBe(true)
  })
})

describe('safeRedirect', () => {
  it.each(['/admin/invoices', '/admin/users?page=2', '/admin'])('keeps the app path %s', (path) => {
    expect(safeRedirect(path)).toBe(path)
  })

  it.each(['//evil.example', 'https://evil.example', '/\\evil.example', 'invoices', undefined, ['/a']])('rejects %s', (value) => {
    expect(safeRedirect(value)).toBeNull()
  })
})
