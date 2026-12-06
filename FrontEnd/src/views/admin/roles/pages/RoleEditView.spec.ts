import type { PermissionGroup, RoleDetails } from '@/services/roles'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'
import { ApiError } from '@/api/errors'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import RoleEditView from './RoleEditView.vue'

const getRole = vi.fn()
const createRole = vi.fn()
const updateRole = vi.fn()
vi.mock('@/services/roles', () => ({
  getPermissionGroups: () => Promise.resolve(groups),
  getRole: (...args: unknown[]) => getRole(...args),
  createRole: (...args: unknown[]) => createRole(...args),
  updateRole: (...args: unknown[]) => updateRole(...args),
  listRoles: vi.fn(),
  deleteRole: vi.fn(),
}))
vi.mock('@/services/adminUsers', () => ({
  listAdminUsersWithRole: () => Promise.resolve({ items: [], totalItems: 0, totalPages: 1, pageNumber: 1, pageSize: 50 }),
}))

const groups: PermissionGroup[] = [{
  groupName: 'Users',
  permissions: [
    { name: 'read_users', shortName: 'Read', displayName: 'Read Users', description: '' },
    { name: 'create_users', shortName: 'Create', displayName: 'Create Users', description: '', parentName: 'read_users' },
  ],
}]

function details(overrides: Partial<RoleDetails> = {}): RoleDetails {
  return { id: 'finance', name: 'Finance Manager', description: 'Invoices', isSuper: false, userCount: 0, permissions: ['read_users'], ...overrides }
}

async function mountAt(path: string, permissions = ['read_roles', 'create_roles', 'update_roles', 'delete_roles']) {
  useAuthStore().user = {
    id: 'me',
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
      { path: '/admin/roles', name: 'roles', component: { render: () => null } },
      { path: '/admin/roles/new', name: 'role-create', component: RoleEditView },
      { path: '/admin/roles/:id', name: 'role', component: RoleEditView, props: true },
    ],
  })
  await router.push(path)
  await router.isReady()
  const App = { render: () => h(TooltipProvider, () => h(RouterView)) }
  const view = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return { view, router }
}

describe('RoleEditView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    getRole.mockReset()
    createRole.mockReset()
    updateRole.mockReset()
    document.body.innerHTML = ''
  })

  it('unlocks Create only once Read is ticked, and counts the changes', async () => {
    getRole.mockResolvedValue(details({ permissions: [] }))
    const { view } = await mountAt('/admin/roles/finance')

    const create = view.find('[data-test="permission-create_users"]')
    expect(create.attributes('disabled')).toBeDefined()
    await view.find('[data-test="permission-read_users"]').trigger('click')

    expect(view.find('[data-test="permission-create_users"]').attributes('disabled')).toBeUndefined()
    expect(view.find('[data-test="changes"]').text()).toBe('1 unsaved change')
    expect(view.find('[data-test="permission-count"]').text()).toBe('1 of 2')
  })

  it('saves the role and says so', async () => {
    getRole.mockResolvedValue(details())
    updateRole.mockResolvedValue(details({ name: 'Finance' }))
    const { view } = await mountAt('/admin/roles/finance')

    await view.find('[data-test="name"]').setValue('Finance')
    await view.find('form').trigger('submit')
    await flushPromises()

    expect(updateRole).toHaveBeenCalledWith('finance', { name: 'Finance', description: 'Invoices', permissions: ['read_users'] })
    expect(view.find('[data-test="saved"]').text()).toContain('Changes saved')
    expect(view.find('[data-test="changes"]').text()).toBe('No unsaved changes')
  })

  it('shows a taken name under the name field', async () => {
    createRole.mockRejectedValue(new ApiError(400, 'Action Failed', 'There\'s already a role named Support. Choose another name.', [
      { message: 'There\'s already a role named Support. Choose another name.', key: 'Name' } as never,
    ]))
    const { view } = await mountAt('/admin/roles/new')

    await view.find('[data-test="name"]').setValue('Support')
    await view.find('form').trigger('submit')
    await flushPromises()

    expect(view.find('#role-name-message').text()).toBe('There\'s already a role named Support. Choose another name.')
    expect(view.find('[data-test="name"]').attributes('aria-invalid')).toBe('true')
  })

  it('asks for a name before creating', async () => {
    const { view } = await mountAt('/admin/roles/new')

    await view.find('form').trigger('submit')
    await flushPromises()

    expect(createRole).not.toHaveBeenCalled()
    expect(view.find('#role-name-message').text()).toBe('Enter a role name.')
  })

  it('opens a new role on its own page after creating it', async () => {
    createRole.mockResolvedValue(details({ id: 'new-id', name: 'Collections' }))
    getRole.mockResolvedValue(details({ id: 'new-id', name: 'Collections' }))
    const { view, router } = await mountAt('/admin/roles/new')

    await view.find('[data-test="name"]').setValue('Collections')
    await view.find('form').trigger('submit')
    await flushPromises()

    expect(router.currentRoute.value.fullPath).toBe('/admin/roles/new-id')
    expect(view.find('[data-test="saved"]').text()).toContain('Role created')
  })

  it.each([
    ['the Owner role', details({ isSuper: true, name: 'Owner' }), ['read_roles', 'update_roles'], 'Owner can\'t be edited or deleted'],
    ['your own role', details({ id: 'support', name: 'Support' }), ['read_roles', 'update_roles'], 'This is your role'],
    ['a role without update_roles', details(), ['read_roles'], 'You can view this role'],
  ])('shows %s read-only', async (_, role, permissions, note) => {
    getRole.mockResolvedValue(role)
    const { view } = await mountAt(`/admin/roles/${role.id}`, permissions)

    expect(view.find('[data-test="lock-note"]').text()).toContain(note)
    expect(view.find('[data-test="save"]').exists()).toBe(false)
    expect(view.find('[data-test="name"]').attributes('readonly')).toBeDefined()
    expect(view.find('[data-test="permission-read_users"]').attributes('disabled')).toBeDefined()
  })

  it('only lets an unused role be deleted', async () => {
    getRole.mockResolvedValue(details({ userCount: 2 }))
    const { view } = await mountAt('/admin/roles/finance')

    expect(view.find('[data-test="delete"]').attributes('disabled')).toBeDefined()
    expect(view.text()).toContain('Give its 2 admins another role first.')
  })

  it('says when the role doesn\'t exist', async () => {
    getRole.mockRejectedValue(new ApiError(404, 'Not found', 'Role not found.'))
    const { view } = await mountAt('/admin/roles/missing')

    expect(view.find('[data-test="empty"]').text()).toContain('This role doesn\'t exist')
  })
})
