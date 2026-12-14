import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import OrganizationsListView from './OrganizationsListView.vue'

const listOrganizations = vi.fn()
vi.mock('@/services/organizations', () => ({ listOrganizations: (...args: unknown[]) => listOrganizations(...args) }))
vi.mock('@/services/plans', () => ({ listPlans: vi.fn().mockResolvedValue({ items: [] }) }))
vi.mock('@/services/regions', () => ({ lookupRegions: vi.fn().mockResolvedValue({ items: [] }) }))

const organization = {
  id: 'org-1',
  name: 'Indus Logistics',
  slug: 'indus-logistics',
  isActive: true,
  createdAt: '2026-12-13T10:00:00Z',
  countryCode: 'PK',
  countryName: 'Pakistan',
  ownerName: 'Amna Khan',
  ownerEmail: 'amna@indus.example',
  subscription: null,
}

describe('OrganizationsListView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    listOrganizations.mockReset()
    document.body.innerHTML = ''
  })

  it('opens the organization page from the row menu', async () => {
    listOrganizations.mockResolvedValue({ items: [organization], totalItems: 1, totalPages: 1, pageNumber: 1, pageSize: 10 })
    useAuthStore().user = {
      id: 'me',
      firstName: 'Maya',
      lastName: 'Torres',
      fullName: 'Maya Torres',
      email: 'maya@example.com',
      roleId: 'support',
      defaultLoginPage: '/admin',
      permissions: ['read_organizations'],
    }
    const router = createRouter({
      history: createMemoryHistory(),
      routes: [
        { path: '/admin/organizations', name: 'organizations', component: OrganizationsListView },
        { path: '/admin/organizations/:id', name: 'organization', component: { render: () => h('div') } },
        { path: '/admin/organizations/new', name: 'organization-create', component: { render: () => h('div') } },
      ],
    })
    await router.push('/admin/organizations')
    await router.isReady()
    const view = mount({ render: () => h(TooltipProvider, () => h(OrganizationsListView)) }, { global: { plugins: [router] }, attachTo: document.body })
    await flushPromises()

    const trigger = view.find('[data-test="actions-indus-logistics"]')
    expect(trigger.attributes('aria-label')).toBe('Actions for Indus Logistics')
    await trigger.trigger('keydown', { key: 'Enter' })
    await flushPromises()
    const item = document.querySelector<HTMLElement>('[data-test="view-indus-logistics"]')!
    expect(item.textContent).toBe('View organization')
    item.click()
    await flushPromises()

    expect(router.currentRoute.value.name).toBe('organization')
    expect(router.currentRoute.value.params.id).toBe('org-1')
    view.unmount()
  })
})
