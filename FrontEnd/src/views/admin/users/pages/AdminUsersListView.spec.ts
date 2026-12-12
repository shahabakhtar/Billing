import type { AdminUser } from '@/services/adminUsers'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { ApiError } from '@/api/errors'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import AdminUsersListView from './AdminUsersListView.vue'

const listAdminUsers = vi.fn()
vi.mock('@/services/adminUsers', () => ({ listAdminUsers: (...args: unknown[]) => listAdminUsers(...args) }))

function user(overrides: Partial<AdminUser> = {}): AdminUser {
  return {
    id: crypto.randomUUID(),
    firstName: 'Ayesha',
    lastName: 'Raza',
    fullName: 'Ayesha Raza',
    email: 'ayesha.raza@example.com',
    phoneNumber: '',
    title: '',
    color: '',
    avatar: '',
    timeZone: 'UTC',
    status: 'Active',
    lockReason: null,
    lockedAt: null,
    roleId: null,
    roleName: 'Finance Manager',
    isSuper: false,
    lastLogin: null,
    inviteExpiresAt: null,
    ...overrides,
  }
}

function page(items: AdminUser[], totalItems = items.length, totalPages = Math.max(1, Math.ceil(totalItems / 10))) {
  return { items, totalItems, totalPages, pageNumber: 1, pageSize: 10 }
}

async function mountAt(path = '/admin/users') {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/admin/users', name: 'admin-users', component: AdminUsersListView },
      { path: '/admin/users/:id', name: 'admin-user', component: { render: () => null } },
    ],
  })
  await router.push(path)
  await router.isReady()
  // App.vue wraps every page in a TooltipProvider; do the same here.
  const view = mount({ render: () => h(TooltipProvider, () => h(AdminUsersListView)) }, { global: { plugins: [router] } })
  await flushPromises()
  return { view, router }
}

describe('AdminUsersListView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    listAdminUsers.mockReset()
    useAuthStore().user = {
      id: 'me',
      firstName: 'System',
      lastName: 'Admin',
      fullName: 'System Admin',
      email: 'admin@billing.local',
      defaultLoginPage: '/admin',
      permissions: ['read_users'],
    }
  })

  afterEach(() => {
    vi.useRealTimers()
    localStorage.clear()
  })

  it('asks the API for the first page sorted by name', async () => {
    listAdminUsers.mockResolvedValue(page([user()]))

    await mountAt()

    expect(listAdminUsers).toHaveBeenCalledWith({ search: '', filters: {}, sort: 'name', dir: 'asc', page: 1, size: 10 })
  })

  it('shows each admin with role, status and last sign-in, and marks the signed-in admin', async () => {
    listAdminUsers.mockResolvedValue(page([
      user({ id: 'me', fullName: 'System Admin', firstName: 'System', lastName: 'Admin', email: 'admin@billing.local', roleName: 'Owner' }),
      user({ fullName: 'Hamza Siddiqui', status: 'Locked', lockReason: 'TooManyAttempts' }),
      user({ fullName: 'Omar Haddad', status: 'Invited', roleName: null }),
    ]))

    const { view } = await mountAt()

    const rows = view.findAll('[data-test="row"]')
    expect(rows).toHaveLength(3)
    expect(rows[0]!.text()).toContain('System Admin')
    expect(rows[0]!.text()).toContain('You')
    expect(rows[1]!.text()).toContain('After 5 wrong passwords')
    expect(rows[2]!.text()).toContain('No role')
    expect(rows[2]!.text()).toContain('Not signed in yet')
    expect(view.find('[data-test="count"]').text()).toBe('Showing 1–3 of 3 admin users')
  })

  it('reads search, status, sort and page from the URL', async () => {
    listAdminUsers.mockResolvedValue(page([user()], 30, 3))

    await mountAt('/admin/users?q=raza&status=Locked&sort=lastLogin&dir=desc&page=2')

    expect(listAdminUsers).toHaveBeenCalledWith({ search: 'raza', filters: { status: 'Locked' }, sort: 'lastLogin', dir: 'desc', page: 2, size: 10 })
  })

  it('searches after typing stops and goes back to the first page', async () => {
    listAdminUsers.mockResolvedValue(page([user()], 30, 3))
    const { view, router } = await mountAt('/admin/users?page=2')
    vi.useFakeTimers()

    await view.find('[data-test="search"]').setValue('omar')
    expect(router.currentRoute.value.query.q).toBeUndefined()
    await vi.advanceTimersByTimeAsync(300)
    vi.useRealTimers()
    await flushPromises()

    expect(router.currentRoute.value.query).toEqual({ q: 'omar' })
    expect(listAdminUsers).toHaveBeenLastCalledWith(expect.objectContaining({ search: 'omar', page: 1 }))
  })

  it('sorts by last sign-in, most recent first, when the header is clicked', async () => {
    listAdminUsers.mockResolvedValue(page([user()]))
    const { view, router } = await mountAt()

    await view.find('[data-test="sort-lastLogin"]').trigger('click')
    await flushPromises()

    expect(router.currentRoute.value.query).toMatchObject({ sort: 'lastLogin', dir: 'desc' })
    expect(view.find('th[aria-sort="descending"]').text()).toContain('Last sign-in')
  })

  it('moves to the last page when the URL points past it', async () => {
    listAdminUsers.mockResolvedValue(page([user()], 12, 2))

    const { router } = await mountAt('/admin/users?page=9')

    expect(router.currentRoute.value.query.page).toBe('2')
  })

  it('offers to clear filters when nothing matches', async () => {
    listAdminUsers.mockResolvedValue(page([], 0, 0))
    const { view, router } = await mountAt('/admin/users?q=nobody&status=Locked')

    expect(view.find('[data-test="empty"]').text()).toContain('No admin users match these filters')
    await view.find('[data-test="empty"] button').trigger('click')
    await flushPromises()

    expect(router.currentRoute.value.query).toEqual({})
  })

  it('shows the error and loads again on request', async () => {
    listAdminUsers.mockRejectedValueOnce(new ApiError(500, 'Server error', 'An unexpected error occurred.'))
    listAdminUsers.mockResolvedValueOnce(page([user()]))
    const { view } = await mountAt()

    expect(view.find('[role="alert"]').text()).toContain('Couldn\'t load admin users.')
    await view.find('[role="alert"] button').trigger('click')
    await flushPromises()

    expect(view.find('[role="alert"]').exists()).toBe(false)
    expect(view.findAll('[data-test="row"]')).toHaveLength(1)
  })
})
