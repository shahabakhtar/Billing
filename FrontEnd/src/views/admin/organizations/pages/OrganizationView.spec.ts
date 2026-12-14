import type { OrganizationDetails, OrganizationInvoice, OrganizationInvoiceDetails } from '@/services/organizations'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import OrganizationView from './OrganizationView.vue'

const invoice: OrganizationInvoice = {
  id: 'inv-1', number: 'INV-0001', kind: 'First', status: 'Open', currency: 'PKR', total: 13500, planName: 'Business',
  periodStart: '2026-12-27', periodLastDay: '2027-01-26', issuedAt: '2026-12-13T10:00:00Z', dueOn: '2026-12-27', payableUntil: '2027-01-26',
}

const organization: OrganizationDetails = {
  id: 'org-1', name: 'Indus Logistics', slug: 'indus-logistics', isActive: true, createdAt: '2026-12-13T10:00:00Z', trialUsedAt: '2026-12-13T10:00:00Z',
  legalName: '', registrationNumber: '', email: '', phoneNumber: '', website: '', countryCode: 'PK', countryName: 'Pakistan',
  companySize: 'From11To50', industry: 'SoftwareAndIt', currency: 'PKR', timeZone: 'UTC', dateFormat: 'dd MMM yyyy',
  users: [{ id: 'u1', firstName: 'Sara', lastName: 'Khan', email: 'sara@indus.pk', isOwner: true, addedAt: '2026-12-13T10:00:00Z' }],
  subscription: {
    id: 's1', status: 'Trialing', planId: 'business', planName: 'Business', isUnrestricted: false, versionNumber: 1, interval: 'Monthly',
    regionName: 'Asia', gatewayName: 'Cash', currency: 'PKR', amount: 9500, startedAt: '2026-12-13T10:00:00Z',
    currentPeriodStart: '2026-12-27', currentPeriodLastDay: '2027-01-26', trialEndsAt: '2026-12-27',
    applications: [{
      applicationId: 'suites',
      name: 'Suites',
      features: [{ applicationFeatureId: 'users', name: 'Users', kind: 'Quota', unitLabel: 'users', isEnabled: true, isUnlimited: false, quantity: 10, pendingExtra: 5, activeExtra: 0, maxAdditionalQuantity: 20, additionalQuantityStep: 5, pendingInvoiceNumber: 'INV-0001' }],
    }],
  },
  nextInvoice: { id: 'inv-1', number: 'INV-0001', currency: 'PKR', total: 13500, dueOn: '2026-12-27' },
  invoiceCount: 1,
  applications: [{ applicationId: 'suites', name: 'Suites', inPlan: true }],
}

const details: OrganizationInvoiceDetails = {
  ...invoice, amountDue: 13500, interval: 'Monthly', gatewayName: 'Cash', trialEndsAt: '2026-12-27',
  sellerName: 'Teamstack', sellerAddress: '', sellerEmail: 'billing@example.com', payerName: 'Indus Logistics', payerAddress: '', payerEmail: 'sara@indus.pk',
  lines: [{ lineType: 'Plan', description: 'Business, monthly', quantity: 1, unitAmount: 9500, lineTotal: 9500 }],
}

const getOrganizationInvoice = vi.fn()
vi.mock('@/services/organizations', () => ({
  getOrganization: vi.fn(() => Promise.resolve(organization)),
  getOrganizationInvoices: vi.fn(() => Promise.resolve([invoice])),
  getOrganizationInvoice: (...args: unknown[]) => getOrganizationInvoice(...args),
}))

async function mountView(tab?: string) {
  useAuthStore().user = {
    id: 'me', firstName: 'Maya', lastName: 'Torres', fullName: 'Maya Torres', email: 'maya@example.com', roleId: 'support', defaultLoginPage: '/admin',
    permissions: ['read_organizations'],
  }
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/admin/organizations', name: 'organizations', component: { render: () => null } },
      { path: '/admin/organizations/:id', name: 'organization', component: OrganizationView, props: true },
      { path: '/admin/plans/:id', name: 'plan', component: { render: () => null } },
    ],
  })
  await router.push({ path: '/admin/organizations/org-1', query: tab ? { tab } : {} })
  await router.isReady()
  const view = mount({ components: { TooltipProvider, OrganizationView }, template: '<TooltipProvider><OrganizationView id="org-1" /></TooltipProvider>' }, {
    global: { plugins: [router] },
    attachTo: document.body,
  })
  await flushPromises()
  return view
}

describe('OrganizationView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    getOrganizationInvoice.mockReset().mockResolvedValue(details)
    document.body.innerHTML = ''
  })

  it('shows the trial, the next invoice and what the subscription allows now', async () => {
    const view = await mountView('subscription')

    expect(view.find('[data-test="organization-status"]').text()).toBe('Trialing')
    expect(view.find('[data-test="tiles"]').text()).toContain('INV-0001, due')
    // The 5 extra users are on an unpaid invoice, so only the plan's 10 are usable.
    const row = view.find('tbody tr').text()
    expect(row).toContain('+5')
    expect(row).toMatch(/10$/)
  })

  it('opens an invoice view-only from its info button', async () => {
    const view = await mountView('invoices')

    await view.find('[data-test="view-INV-0001"]').trigger('click')
    await flushPromises()

    expect(getOrganizationInvoice).toHaveBeenCalledWith('org-1', 'inv-1')
    const dialog = document.body.querySelector('[data-test="invoice-dialog"]')!
    expect(dialog.textContent).toContain('Teamstack')
    expect(dialog.querySelector('[data-test="invoice-amount-due"]')!.textContent).toContain('PKR 13,500')
    expect(dialog.textContent).toContain('contact us at billing@example.com')
    expect(dialog.querySelectorAll('button').length).toBeLessThanOrEqual(2)
  })
})
