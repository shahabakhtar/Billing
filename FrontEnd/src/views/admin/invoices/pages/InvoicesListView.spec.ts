import type { InvoiceListItem } from '@/services/invoices'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import InvoicesListView from './InvoicesListView.vue'

const item = (number: string, status: InvoiceListItem['status'], gateway: 'cash' | 'polar' = 'cash'): InvoiceListItem => ({
  id: number, number, status, kind: 'First', currency: 'PKR', total: 13500, planName: 'Business', organizationId: 'org-1', organizationName: 'Indus Logistics',
  periodStart: '2026-12-27', periodLastDay: '2027-01-26', issuedAt: '2026-12-13T10:00:00Z', dueOn: '2026-12-27', payableUntil: '2027-01-26', interval: 'Monthly',
  gatewayCode: gateway, gatewayName: gateway === 'cash' ? 'Cash' : 'Polar',
})

const listInvoices = vi.fn()
vi.mock('@/services/invoices', () => ({
  listInvoices: (...args: unknown[]) => listInvoices(...args),
  getPaymentOptions: vi.fn(() => new Promise(() => {})),
  recordPayment: vi.fn(),
}))

async function mountView(query: Record<string, string> = {}, permissions = ['read_invoices', 'record_payments']) {
  useAuthStore().user = {
    id: 'me', firstName: 'Maya', lastName: 'Torres', fullName: 'Maya Torres', email: 'maya@example.com', roleId: 'support', defaultLoginPage: '/admin',
    permissions,
  }
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/admin/invoices', name: 'invoices', component: { render: () => null } },
      { path: '/admin/invoices/:id', name: 'invoice', component: { render: () => null } },
      { path: '/admin/organizations/:id', name: 'organization', component: { render: () => null } },
    ],
  })
  await router.push({ path: '/admin/invoices', query })
  await router.isReady()
  const view = mount({ components: { TooltipProvider, InvoicesListView }, template: '<TooltipProvider><InvoicesListView /></TooltipProvider>' }, {
    global: { plugins: [router] },
    attachTo: document.body,
  })
  await flushPromises()
  return view
}

describe('InvoicesListView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    listInvoices.mockReset().mockResolvedValue({ items: [item('INV-0001', 'Open'), item('INV-0002', 'Paid', 'polar')], totalItems: 2, pageNumber: 1, pageSize: 10, totalPages: 1 })
    localStorage.clear()
    document.body.innerHTML = ''
  })

  it('offers recording only on invoices that are still owed', async () => {
    const view = await mountView()

    expect(view.find('[data-test="record-INV-0001"]').exists()).toBe(true)
    expect(view.find('[data-test="record-INV-0002"]').exists()).toBe(false)
  })

  it('offers no recording without the permission', async () => {
    const view = await mountView({}, ['read_invoices'])

    expect(view.find('[data-test="record-INV-0001"]').exists()).toBe(false)
  })

  it('shows how each invoice is paid', async () => {
    const view = await mountView()

    expect(view.find('[data-test="gateway-INV-0001"]').text()).toBe('Cash')
    expect(view.find('[data-test="gateway-INV-0002"]').text()).toBe('Polar')
  })

  it('filters by how invoices are paid', async () => {
    await mountView({ gateway: 'polar' })

    expect(listInvoices).toHaveBeenLastCalledWith(expect.objectContaining({ filters: { gateway: ['polar'] } }))
  })

  it('reads the filters from the URL, date ranges included', async () => {
    await mountView({ status: 'Open,Overdue', due: '2026-12-01..2026-12-31', issued: 'nonsense' })

    expect(listInvoices).toHaveBeenLastCalledWith(expect.objectContaining({
      filters: { status: ['Open', 'Overdue'], due: '2026-12-01..2026-12-31' },
    }))
  })
})
