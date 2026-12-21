import type { AdminUser } from '@/services/adminUsers'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'
import { ApiError } from '@/api/errors'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import AdminUserView from './AdminUserView.vue'

const getAdminUser = vi.fn()
const updateAdminUser = vi.fn()
const lockAdminUser = vi.fn()
const deleteAdminUser = vi.fn()

vi.mock('@/services/adminUsers', () => ({
  getAdminUser: (...args: unknown[]) => getAdminUser(...args),
  updateAdminUser: (...args: unknown[]) => updateAdminUser(...args),
  lockAdminUser: (...args: unknown[]) => lockAdminUser(...args),
  unlockAdminUser: vi.fn(),
  deleteAdminUser: (...args: unknown[]) => deleteAdminUser(...args),
  resendInvitation: vi.fn(),
  cancelInvitation: vi.fn(),
  changeAdminRole: vi.fn(),
}))

vi.mock('@/services/roles', () => ({
  listRoles: vi.fn().mockResolvedValue({ items: [], totalItems: 0, totalPages: 1, pageNumber: 1, pageSize: 100 }),
}))

function user(overrides: Partial<AdminUser> = {}): AdminUser {
  return {
    id: 'priya',
    firstName: 'Priya',
    lastName: 'Sharma',
    fullName: 'Priya Sharma',
    email: 'priya@example.com',
    phoneNumber: '+1 555 0100',
    title: 'Controller',
    color: '#7C3AED',
    avatar: '',
    timeZone: 'Asia/Kolkata',
    status: 'Active',
    lockReason: null,
    lockedAt: null,
    roleId: 'finance',
    roleName: 'Finance Manager',
    isSuper: false,
    lastLogin: '2026-12-06T09:14:00Z',
    inviteExpiresAt: null,
    ...overrides,
  }
}

async function mountAt(path: string, userId = 'me', permissions = ['read_users', 'update_users', 'delete_users']) {
  useAuthStore().user = {
    id: userId,
    firstName: 'Maya',
    lastName: 'Torres',
    fullName: 'Maya Torres',
    email: 'maya@example.com',
    roleId: 'support',
    defaultLoginPage: '/admin',
    permissions,
  }
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/admin/users', name: 'admin-users', component: { render: () => null } },
      { path: '/admin/users/:id', name: 'admin-user', component: AdminUserView, props: true },
      { path: '/admin/roles/:id', name: 'role', component: { render: () => null } },
    ],
  })
  await router.push(path)
  await router.isReady()
  const App = { render: () => h(TooltipProvider, () => h(RouterView)) }
  const view = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return { view, router }
}

describe('AdminUserView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    getAdminUser.mockReset()
    updateAdminUser.mockReset()
    lockAdminUser.mockReset()
    deleteAdminUser.mockReset()
    document.body.innerHTML = ''
  })

  it('renders user name, email, status and role', async () => {
    getAdminUser.mockResolvedValue(user())
    const { view } = await mountAt('/admin/users/priya')

    expect(view.find('[data-test="user-name"]').text()).toBe('Priya Sharma')
    expect(view.find('[data-test="status-badge"]').text()).toContain('Active')
    expect(view.find('[data-test="role-badge"]').text()).toBe('Finance Manager')
  })

  it('shows EmptyState for a 404', async () => {
    getAdminUser.mockRejectedValue(new ApiError(404, 'Not found', 'Admin not found.'))
    const { view } = await mountAt('/admin/users/missing')

    expect(view.find('[data-test="empty"]').exists()).toBe(true)
  })

  it('switches profile to edit mode and saves', async () => {
    getAdminUser.mockResolvedValue(user())
    updateAdminUser.mockResolvedValue(user({ firstName: 'Pri', fullName: 'Pri Sharma' }))
    const { view } = await mountAt('/admin/users/priya')

    await view.find('[data-test="edit-btn"]').trigger('click')
    await view.find('[data-test="firstName"]').setValue('Pri')
    await view.find('[data-test="save-profile"]').trigger('click')
    await flushPromises()

    expect(updateAdminUser).toHaveBeenCalledWith('priya', expect.objectContaining({ firstName: 'Pri' }))
    expect(view.find('[data-test="user-name"]').text()).toBe('Pri Sharma')
  })

  it('shows server error under the name field', async () => {
    getAdminUser.mockResolvedValue(user())
    updateAdminUser.mockRejectedValue(new ApiError(400, 'Validation failed', 'Name taken.', [
      { message: 'Name taken.', key: 'FirstName' } as never,
    ]))
    const { view } = await mountAt('/admin/users/priya')

    await view.find('[data-test="edit-btn"]').trigger('click')
    await view.find('[data-test="save-profile"]').trigger('click')
    await flushPromises()

    expect(view.find('#user-firstName-message').text()).toBe('Name taken.')
  })

  it('opens lock dialog and calls lockAdminUser', async () => {
    getAdminUser.mockResolvedValue(user())
    lockAdminUser.mockResolvedValue(user({ status: 'Locked', lockReason: 'LockedByAdmin', lockedAt: '2026-12-06T11:00:00Z' }))
    const { view } = await mountAt('/admin/users/priya')

    await view.find('[data-test="more-actions"]').trigger('click')
    await flushPromises()

    // dropdown portal renders into document.body
    const lockItem = Array.from(document.body.querySelectorAll('[role="menuitem"]'))
      .find(el => el.textContent?.trim() === 'Lock account') as HTMLElement | undefined
    lockItem?.click()
    await flushPromises()

    // ConfirmDialog confirm button
    const confirmBtn = Array.from(document.body.querySelectorAll('button'))
      .filter(b => b.textContent?.trim() === 'Lock account').at(-1) as HTMLElement | undefined
    confirmBtn?.click()
    await flushPromises()

    expect(lockAdminUser).toHaveBeenCalledWith('priya')
  })

  it('puts the other actions in the ... menu, text only, and the destructive ones together at the bottom', async () => {
    getAdminUser.mockResolvedValue(user({ status: 'Invited' }))
    const { view } = await mountAt('/admin/users/priya', 'me', ['read_users', 'create_users', 'update_users', 'delete_users'])

    const trigger = view.find('[data-test="more-actions"]')
    expect(trigger.find('svg').classes().join(' ')).toMatch(/lucide-ellipsis(?!-vertical)/)
    await trigger.trigger('click')
    await flushPromises()

    const entries = Array.from(document.body.querySelectorAll<HTMLElement>('[role="menuitem"], [role="separator"]'))
      .map(el => el.getAttribute('role') === 'separator' ? '---' : el.dataset.test)
    expect(entries).toEqual(['change-role', 'lock-account', '---', 'cancel-invitation', 'delete-item'])
    for (const item of document.body.querySelectorAll('[role="menuitem"]'))
      expect(item.querySelector('svg')).toBeNull()
    const destructive = Array.from(document.body.querySelectorAll<HTMLElement>('[data-variant="destructive"]')).map(el => el.dataset.test)
    expect(destructive).toEqual(['cancel-invitation', 'delete-item'])
  })

  it('deletes admin and navigates to list', async () => {
    getAdminUser.mockResolvedValue(user())
    deleteAdminUser.mockResolvedValue(undefined)
    const { view, router } = await mountAt('/admin/users/priya')

    await view.find('[data-test="more-actions"]').trigger('click')
    await flushPromises()

    const deleteItem = Array.from(document.body.querySelectorAll('[role="menuitem"]'))
      .find(el => el.textContent?.trim() === 'Delete admin') as HTMLElement | undefined
    deleteItem?.click()
    await flushPromises()

    const deleteBtn = Array.from(document.body.querySelectorAll('button'))
      .filter(b => b.textContent?.trim() === 'Delete admin').at(-1) as HTMLElement | undefined
    deleteBtn?.click()
    await flushPromises()

    expect(deleteAdminUser).toHaveBeenCalledWith('priya')
    expect(router.currentRoute.value.name).toBe('admin-users')
  })

  it('shows "Your account" badge and no delete for self', async () => {
    getAdminUser.mockResolvedValue(user({ id: 'me' }))
    const { view } = await mountAt('/admin/users/me')

    expect(view.text()).toContain('Your account')
    expect(view.find('[data-test="delete-item"]').exists()).toBe(false)
  })
})
