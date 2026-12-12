import type { Region } from '@/services/regions'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import RegionsListView from './RegionsListView.vue'

const listRegions = vi.fn()
vi.mock('@/services/regions', () => ({
  listRegions: (...args: unknown[]) => listRegions(...args),
  setDefaultRegion: vi.fn(),
  createRegion: vi.fn(),
  updateRegion: vi.fn(),
  regionNameTaken: vi.fn(),
  getRegion: vi.fn(),
  lookupAllCountries: vi.fn(),
  listAllGateways: vi.fn(),
}))

function region(overrides: Partial<Region> = {}): Region {
  return {
    id: crypto.randomUUID(),
    code: 'GULF',
    name: 'Gulf',
    currency: 'AED',
    isActive: true,
    isDefault: false,
    countries: [{ code: 'AE', name: 'United Arab Emirates' }, { code: 'QA', name: 'Qatar' }],
    gateways: [
      { gatewayId: 's', code: 'stripe', name: 'Stripe', isCash: false, isEnabled: true, gatewayIsActive: true },
      { gatewayId: 'c', code: 'cash', name: 'Cash', isCash: true, isEnabled: true, gatewayIsActive: true },
    ],
    hasOnlineGateway: true,
    hasActiveOnlineGateway: true,
    ...overrides,
  }
}

function page(items: Region[]) {
  return { items, totalItems: items.length, totalPages: 1, pageNumber: 1, pageSize: 10 }
}

async function mountAs(permissions: string[], path = '/admin/regions') {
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
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/admin/regions', name: 'regions', component: RegionsListView }] })
  await router.push(path)
  await router.isReady()
  const view = mount({ render: () => h(TooltipProvider, () => h(RegionsListView)) }, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return view
}

describe('RegionsListView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    listRegions.mockReset()
    document.body.innerHTML = ''
  })

  it('shows each region with its first country, a +N button and green or dark gateway capsules', async () => {
    listRegions.mockResolvedValue(page([
      region(),
      region({
        id: 'pk',
        code: 'PAKISTAN',
        name: 'Pakistan',
        currency: 'PKR',
        isDefault: true,
        countries: [],
        gateways: [
          { gatewayId: 'c', code: 'cash', name: 'Cash', isCash: true, isEnabled: true, gatewayIsActive: true },
          { gatewayId: 's', code: 'stripe', name: 'Stripe', isCash: false, isEnabled: false, gatewayIsActive: true },
        ],
        hasActiveOnlineGateway: false,
      }),
    ]))

    const view = await mountAs(['read_regions', 'create_regions', 'update_regions'])

    const text = view.text()
    expect(text).toContain('United Arab Emirates')
    expect(view.find('[data-test="countries-more"]').text()).toContain('+1')
    expect(text).toContain('Every country not in another region')
    expect(view.find('[data-test="default-badge"]').exists()).toBe(true)
    expect(view.find('[data-test="gateway-warning"]').text()).toContain('No online gateway enabled')
    const capsules = view.findAll('[data-on]').map(capsule => [capsule.text(), capsule.attributes('data-on')])
    expect(capsules).toContainEqual(['Stripe', 'true'])
    expect(capsules).toContainEqual(['Stripe', 'false'])
    expect(view.find('[data-test="create-region"]').exists()).toBe(true)
  })

  it('hides Create region and the row actions for a read-only admin', async () => {
    listRegions.mockResolvedValue(page([region()]))

    const view = await mountAs(['read_regions'])

    expect(view.find('[data-test="create-region"]').exists()).toBe(false)
    expect(view.find('[data-test="actions-GULF"]').exists()).toBe(false)
  })

  it('sorts by region, currency, and status, and leaves countries and gateways unsorted', async () => {
    listRegions.mockResolvedValue(page([region()]))

    const view = await mountAs(['read_regions'])

    expect(view.find('[data-test="sort-name"]').exists()).toBe(true)
    expect(view.find('[data-test="sort-currency"]').exists()).toBe(true)
    expect(view.find('[data-test="sort-status"]').exists()).toBe(true)
    expect(view.find('[data-test="sort-countries"]').exists()).toBe(false)
    expect(view.find('[data-test="sort-gateways"]').exists()).toBe(false)

    await view.find('[data-test="sort-currency"]').trigger('click')
    await flushPromises()

    expect(listRegions).toHaveBeenLastCalledWith(expect.objectContaining({ sort: 'currency', dir: 'asc' }))
  })

  it('reads the search from the URL, so a country finds its region', async () => {
    listRegions.mockResolvedValue(page([region()]))

    await mountAs(['read_regions'], '/admin/regions?q=qatar')

    expect(listRegions).toHaveBeenCalledWith(expect.objectContaining({ search: 'qatar', page: 1 }))
  })
})
