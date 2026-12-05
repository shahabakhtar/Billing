import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/lib/api'
import { useAuthStore } from './auth'

const post = vi.fn()
const get = vi.fn()
vi.mock('@/services/http', () => ({
  api: {
    post: (...args: unknown[]) => post(...args),
    get: (...args: unknown[]) => get(...args),
  },
}))

const user = {
  id: 'u1',
  firstName: 'Ayesha',
  lastName: 'Raza',
  fullName: 'Ayesha Raza',
  email: 'ayesha.raza@example.com',
  roleName: 'Finance Manager',
  defaultLoginPage: '/admin',
  permissions: ['read_invoices', 'read_plans'],
}

describe('auth store', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    localStorage.clear()
    sessionStorage.clear()
    post.mockReset()
    get.mockReset()
  })

  it('signs in through the system login endpoint and keeps the session for the tab only by default', async () => {
    post.mockResolvedValue({ token: 'jwt-1', user })
    const auth = useAuthStore()

    await auth.login('  ayesha.raza@example.com ', 'secret', false)

    expect(post).toHaveBeenCalledWith('/api/auth/system/login', { email: 'ayesha.raza@example.com', password: 'secret', rememberMe: false })
    expect(auth.isAuthenticated).toBe(true)
    expect(auth.initials).toBe('AR')
    expect(sessionStorage.getItem('billing.session')).toContain('jwt-1')
    expect(localStorage.getItem('billing.session')).toBeNull()
  })

  it('keeps the session in localStorage when "keep me signed in" is ticked', async () => {
    post.mockResolvedValue({ token: 'jwt-2', user })
    const auth = useAuthStore()

    await auth.login('ayesha.raza@example.com', 'secret', true)

    expect(localStorage.getItem('billing.session')).toContain('jwt-2')
    expect(sessionStorage.getItem('billing.session')).toBeNull()
  })

  it('leaves the user signed out when the server rejects the password', async () => {
    post.mockRejectedValue(new ApiError(401, 'Unauthorized', 'Email or password didn\'t match.'))
    const auth = useAuthStore()

    await expect(auth.login('ayesha.raza@example.com', 'wrong', false)).rejects.toThrow('didn\'t match')
    expect(auth.isAuthenticated).toBe(false)
    expect(sessionStorage.getItem('billing.session')).toBeNull()
  })

  it('restores a saved session and answers permission checks', () => {
    localStorage.setItem('billing.session', JSON.stringify({ token: 'jwt-3', user }))
    const auth = useAuthStore()

    auth.restore()

    expect(auth.isAuthenticated).toBe(true)
    expect(auth.remember).toBe(true)
    expect(auth.can('read_invoices')).toBe(true)
    expect(auth.can('create_users')).toBe(false)
  })

  it('ignores a corrupted saved session', () => {
    sessionStorage.setItem('billing.session', '{not json')
    const auth = useAuthStore()

    auth.restore()

    expect(auth.isAuthenticated).toBe(false)
    expect(sessionStorage.getItem('billing.session')).toBeNull()
  })

  it('signs out locally even when the server logout call fails', async () => {
    localStorage.setItem('billing.session', JSON.stringify({ token: 'jwt-4', user }))
    post.mockRejectedValue(new ApiError(401, 'Unauthorized', 'Token not found'))
    const auth = useAuthStore()
    auth.restore()

    await auth.logout()

    expect(post).toHaveBeenCalledWith('/api/auth/logout')
    expect(auth.isAuthenticated).toBe(false)
    expect(localStorage.getItem('billing.session')).toBeNull()
  })

  it('refreshes permissions from /api/me when verifying a restored session', async () => {
    sessionStorage.setItem('billing.session', JSON.stringify({ token: 'jwt-5', user }))
    get.mockResolvedValue({ id: 'u1', permissions: ['read_users'] })
    const auth = useAuthStore()
    auth.restore()

    await auth.verify()

    expect(get).toHaveBeenCalledWith('/api/me')
    expect(auth.can('read_users')).toBe(true)
    expect(auth.can('read_invoices')).toBe(false)
    expect(sessionStorage.getItem('billing.session')).toContain('read_users')
  })

  it('drops a restored session the server no longer accepts', async () => {
    sessionStorage.setItem('billing.session', JSON.stringify({ token: 'expired', user }))
    get.mockRejectedValue(new ApiError(401, 'Unauthorized', 'Unauthorized User.'))
    const auth = useAuthStore()
    auth.restore()

    await auth.verify()

    expect(auth.isAuthenticated).toBe(false)
  })
})
