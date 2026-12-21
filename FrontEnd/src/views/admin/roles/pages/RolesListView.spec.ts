import type { Role } from '@/services/roles'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import RolesListView from './RolesListView.vue'

const listRoles = vi.fn()
vi.mock('@/services/roles', () => ({
  listRoles: (...args: unknown[]) => listRoles(...args),
  getPermissionGroups: () => Promise.resolve([{ groupName: 'Users', permissions: Array.from({ length: 17 }, (_, i) => ({ name: `p${i}` })) }]),
  deleteRole: vi.fn(),
}))

function role(overrides: Partial<Role> = {}): Role {
  return { id: crypto.randomUUID(), name: 'Finance Manager', description: 'Invoices', isSuper: false, userCount: 4, permissionCount: 7, ...overrides }
}

function page(items: Role[]) {
  return { items, totalItems: items.length, totalPages: 1, pageNumber: 1, pageSize: 10 }
}

async function mountAs(permissions: string[], path = '/admin/roles') {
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
      { path: '/admin/roles', name: 'roles', component: RolesListView },
      { path: '/admin/roles/new', name: 'role-create', component: { render: () => null } },
      { path: '/admin/roles/:id', name: 'role', component: { render: () => null } },
    ],
  })
  await router.push(path)
  await router.isReady()
  const view = mount({ render: () => h(TooltipProvider, () => h(RolesListView)) }, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return view
}

describe('RolesListView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    listRoles.mockReset()
    document.body.innerHTML = ''
  })

  it('lists each role with its admins, permissions and badges', async () => {
    listRoles.mockResolvedValue(page([
      role({ id: 'owner', name: 'Owner', isSuper: true, userCount: 2, permissionCount: 17 }),
      role({ id: 'support', name: 'Support', userCount: 1, permissionCount: 6 }),
      role({ id: 'onboarding', name: 'Onboarding', userCount: 0, permissionCount: 3 }),
    ]))

    const view = await mountAs(['read_roles', 'create_roles', 'update_roles', 'delete_roles'])

    const rows = view.findAll('[data-test="row"]')
    expect(rows[0]!.text()).toContain('Super admin')
    expect(rows[0]!.text()).toContain('2 admins')
    expect(rows[0]!.text()).toContain('17 of 17')
    expect(rows[1]!.text()).toContain('Your role')
    expect(rows[1]!.text()).toContain('1 admin')
    expect(rows[2]!.text()).toContain('None')
    expect(view.find('[data-test="create-role"]').exists()).toBe(true)
  })

  it('shows Delete role in red, below a line, when the role has no admins', async () => {
    listRoles.mockResolvedValue(page([role({ id: 'onboarding', name: 'Onboarding', userCount: 0 })]))
    const view = await mountAs(['read_roles', 'delete_roles'])

    await view.find('[data-test="row-menu"]').trigger('click')
    await flushPromises()

    const entries = Array.from(document.body.querySelectorAll<HTMLElement>('[role="menuitem"], [role="separator"]'))
      .map(el => el.getAttribute('role') === 'separator' ? '---' : el.textContent!.trim())
    expect(entries).toEqual([expect.any(String), '---', 'Delete role'])
    expect(document.body.querySelector('[data-test="delete-role"]')!.getAttribute('data-variant')).toBe('destructive')
  })

  it('hides Create role without create_roles', async () => {
    listRoles.mockResolvedValue(page([role()]))

    const view = await mountAs(['read_roles'])

    expect(view.find('[data-test="create-role"]').exists()).toBe(false)
  })

  it('reads the search and page from the URL', async () => {
    listRoles.mockResolvedValue(page([role()]))

    await mountAs(['read_roles'], '/admin/roles?q=fin&page=2')

    expect(listRoles).toHaveBeenCalledWith({ search: 'fin', filters: {}, sort: 'name', dir: 'asc', page: 2, size: 10 })
  })

  it('shows the empty search with a way out', async () => {
    listRoles.mockResolvedValue(page([]))

    const view = await mountAs(['read_roles'], '/admin/roles?q=nothing')

    expect(view.find('[data-test="empty"]').text()).toContain('No role matches "nothing"')
  })
})
