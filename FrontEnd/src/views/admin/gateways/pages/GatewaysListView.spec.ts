import type { Gateway } from '@/services/gateways'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import GatewaysListView from './GatewaysListView.vue'

const listGateways = vi.fn()
const getGateway = vi.fn()
vi.mock('@/services/gateways', () => ({
  listGateways: (...args: unknown[]) => listGateways(...args),
  getGateway: (...args: unknown[]) => getGateway(...args),
}))

function gateway(overrides: Partial<Gateway> = {}): Gateway {
  return { id: 'stripe', code: 'stripe', name: 'Stripe', isCash: false, isMerchantOfRecord: false, supportsSubscriptions: true, supportsSeats: true, isActive: true, ...overrides }
}

async function mountView() {
  useAuthStore().user = {
    id: 'me',
    firstName: 'Maya',
    lastName: 'Torres',
    fullName: 'Maya Torres',
    email: 'maya@example.com',
    roleId: 'support',
    defaultLoginPage: '/admin',
    permissions: ['read_gateways'],
  }
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/admin/gateways', name: 'gateways', component: GatewaysListView }] })
  await router.push('/admin/gateways')
  await router.isReady()
  const view = mount({ render: () => h(TooltipProvider, () => h(GatewaysListView)) }, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return view
}

describe('GatewaysListView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    listGateways.mockReset()
    getGateway.mockReset()
    document.body.innerHTML = ''
  })

  it('lists gateways with an Active or Inactive capsule', async () => {
    listGateways.mockResolvedValue({
      items: [gateway({ id: 'cash', code: 'cash', name: 'Cash', isCash: true }), gateway({ id: 'polar', code: 'polar', name: 'Polar', isActive: false, isMerchantOfRecord: true })],
      totalItems: 2,
      totalPages: 1,
      pageNumber: 1,
      pageSize: 10,
    })

    const view = await mountView()

    expect(view.text()).toContain('Cash, recorded by an admin')
    const capsules = view.findAll('[data-on]').map(capsule => [capsule.text(), capsule.attributes('data-on')])
    expect(capsules).toContainEqual(['Active', 'true'])
    expect(capsules).toContainEqual(['Inactive', 'false'])
  })

  it('opens a view-only window with the regions that offer the gateway', async () => {
    listGateways.mockResolvedValue({ items: [gateway()], totalItems: 1, totalPages: 1, pageNumber: 1, pageSize: 10 })
    getGateway.mockResolvedValue({ ...gateway(), regions: [{ regionId: 'g', name: 'Gulf', isEnabled: true }, { regionId: 'p', name: 'Pakistan', isEnabled: false }] })

    const view = await mountView()
    await view.find('[data-test="view-stripe"]').trigger('click')
    await flushPromises()

    expect(getGateway).toHaveBeenCalledWith('stripe')
    const regions = document.querySelector('[data-test="gateway-regions"]')!.textContent!
    expect(regions).toContain('Gulf')
    expect(regions).toContain('Disabled')
    expect(document.body.textContent).toContain('Nothing on this page can be changed.')
  })
})
