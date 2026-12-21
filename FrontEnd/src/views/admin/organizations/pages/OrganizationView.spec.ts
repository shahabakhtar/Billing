import type { OrganizationDetails, OrganizationInvoice, OrganizationInvoiceDetails, OrganizationLedger } from '@/services/organizations'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import OrganizationApplicationsTabPage from '../detail/tabs/OrganizationApplicationsTabPage.vue'
import OrganizationInvoicesTabPage from '../detail/tabs/OrganizationInvoicesTabPage.vue'
import OrganizationMoreTab from '../detail/tabs/OrganizationMoreTab.vue'
import OrganizationOverviewTab from '../detail/tabs/OrganizationOverviewTab.vue'
import OrganizationPaymentsTab from '../detail/tabs/OrganizationPaymentsTab.vue'
import OrganizationSubscriptionTab from '../detail/tabs/OrganizationSubscriptionTab.vue'
import OrganizationUsersTab from '../detail/tabs/OrganizationUsersTab.vue'
import { organizationTabName } from '../detail/organizationTabs'
import OrganizationView from './OrganizationView.vue'

const invoice: OrganizationInvoice = {
  id: 'inv-1', number: 'INV-0001', kind: 'First', status: 'Open', currency: 'PKR', total: 13500, planName: 'Business',
  periodStart: '2026-12-27', periodLastDay: '2027-01-26', issuedAt: '2026-12-13T10:00:00Z', dueOn: '2026-12-27', payableUntil: '2027-01-26', interval: 'Monthly',
  gatewayCode: 'cash', gatewayName: 'Cash',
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
  nextInvoice: { id: 'inv-1', number: 'INV-0001', kind: 'First', currency: 'PKR', total: 13500, dueOn: '2026-12-27' },
  invoiceCount: 1,
  applications: [{ applicationId: 'suites', name: 'Suites', inPlan: true, canLink: true }],
}

const details: OrganizationInvoiceDetails = {
  ...invoice, amountDue: 13500, gatewayName: 'Cash', trialEndsAt: '2026-12-27',
  sellerName: 'Teamstack', sellerAddress: '', sellerEmail: 'billing@example.com', payerName: 'Indus Logistics', payerAddress: '', payerEmail: 'sara@indus.pk',
  statusLabel: 'Open', kindLabel: 'First', regionCode: 'ASIA', applications: ['Suites', 'TimeLinks'], startedAt: '2026-12-13T10:00:00Z',
  payWith: 'Cash or bank transfer', howToPay: 'Contact us at billing@example.com to pay by cash or bank transfer.',
  lines: [{ lineType: 'Plan', description: 'Business, monthly', quantity: 1, unitAmount: 9500, lineTotal: 9500, periodText: '27 Dec 2026 – 26 Jan 2027' }],
}

const ledger: OrganizationLedger = {
  items: [{ type: 'Invoice', date: '2026-12-13T10:00:00Z', what: 'Invoice INV-0001 issued', detail: 'First invoice · Business', invoiceId: 'inv-1', invoiceNumber: 'INV-0001', invoiced: 13500, balanceOwed: 13500 }],
  totalItems: 1, pageNumber: 1, pageSize: 10, totalPages: 1, currency: 'PKR', totalInvoiced: 13500, totalPaid: 0, balanceOwed: 13500,
}
const invoicePage = { items: [invoice], totalItems: 1, pageNumber: 1, pageSize: 10, totalPages: 1 }

const getOrganization = vi.fn()
const getOrganizationInvoice = vi.fn()
const listOrganizationInvoices = vi.fn()
const listOrganizationLedger = vi.fn()
const downloadOrganizationInvoicePdf = vi.fn()
const saveBlob = vi.fn()
const getPaymentOptions = vi.fn(() => new Promise(() => {}))
vi.mock('@/services/invoices', () => ({
  getPaymentOptions: (...args: unknown[]) => getPaymentOptions(...args as []),
  recordPayment: vi.fn(),
}))
vi.mock('@/services/organizations', () => ({
  getOrganization: (...args: unknown[]) => getOrganization(...args),
  getOrganizationInvoice: (...args: unknown[]) => getOrganizationInvoice(...args),
  listOrganizationInvoices: (...args: unknown[]) => listOrganizationInvoices(...args),
  listOrganizationLedger: (...args: unknown[]) => listOrganizationLedger(...args),
  downloadOrganizationInvoicePdf: (...args: unknown[]) => downloadOrganizationInvoicePdf(...args),
  getExtrasOptions: () => new Promise(() => {}),
  buyExtras: vi.fn(),
}))
vi.mock('@/lib/download', () => ({ saveBlob: (...args: unknown[]) => saveBlob(...args) }))

async function mountView(tab?: string, permissions = ['read_organizations', 'record_payments', 'create_organizations', 'create_invoices']) {
  useAuthStore().user = {
    id: 'me', firstName: 'Maya', lastName: 'Torres', fullName: 'Maya Torres', email: 'maya@example.com', roleId: 'support', defaultLoginPage: '/admin',
    permissions,
  }
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/admin/organizations', name: 'organizations', component: { render: () => null } },
      {
        path: '/admin/organizations/:id',
        component: OrganizationView,
        props: true,
        children: [
          { path: '', name: 'organization', redirect: to => ({ name: organizationTabName(to.query.tab), params: to.params }) },
          { path: 'overview', name: 'organization-overview', component: OrganizationOverviewTab },
          { path: 'subscription', name: 'organization-subscription', component: OrganizationSubscriptionTab },
          { path: 'invoices', name: 'organization-invoices', component: OrganizationInvoicesTabPage },
          { path: 'payments', name: 'organization-payments', component: OrganizationPaymentsTab },
          { path: 'users', name: 'organization-users', component: OrganizationUsersTab },
          { path: 'applications', name: 'organization-applications', component: OrganizationApplicationsTabPage },
          { path: 'more', name: 'organization-more', component: OrganizationMoreTab },
        ],
      },
      { path: '/admin/plans/:id', name: 'plan', component: { render: () => null } },
      { path: '/admin/invoices/:id', name: 'invoice', component: { render: () => null } },
    ],
  })
  await router.push({ path: '/admin/organizations/org-1', query: tab ? { tab } : {} })
  await router.isReady()
  const view = mount({ components: { TooltipProvider, RouterView }, template: '<TooltipProvider><RouterView /></TooltipProvider>' }, {
    global: { plugins: [router] },
    attachTo: document.body,
  })
  await flushPromises()
  return view
}

// The actions menu renders its items into the body once it is open.
async function openActions(view: Awaited<ReturnType<typeof mountView>>) {
  await view.find('[data-test="organization-actions"]').trigger('click')
  await flushPromises()
}

const menuItem = (name: string) => document.body.querySelector<HTMLElement>(`[role="menuitem"][data-test="${name}"]`)

describe('OrganizationView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    getOrganization.mockReset().mockResolvedValue(organization)
    getOrganizationInvoice.mockReset().mockResolvedValue(details)
    listOrganizationInvoices.mockReset().mockResolvedValue(invoicePage)
    listOrganizationLedger.mockReset().mockResolvedValue(ledger)
    downloadOrganizationInvoicePdf.mockReset().mockResolvedValue(new Blob(['pdf']))
    saveBlob.mockReset()
    document.body.innerHTML = ''
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('shows the trial, the next invoice and what the subscription allows now', async () => {
    const view = await mountView('subscription')

    expect(view.find('[data-test="organization-status"]').text()).toBe('Trialing')
    // The 5 extra users are on an unpaid invoice, so only the plan's 10 are usable.
    const row = view.find('tbody tr').text()
    expect(row).toContain('+5')
    expect(row).toMatch(/10$/)
  })

  it('collapses an application on the subscription tab to one line and opens it again', async () => {
    const view = await mountView('subscription')
    const toggle = view.find('[data-test="application-toggle-Suites"]')
    expect(toggle.attributes('aria-expanded')).toBe('true')
    expect(view.find('tbody').isVisible()).toBe(true)

    await toggle.trigger('click')

    expect(toggle.attributes('aria-expanded')).toBe('false')
    expect(view.find('tbody').isVisible()).toBe(false)
    expect(toggle.text()).toContain('1 feature included · +5 waiting for payment')

    await toggle.trigger('click')

    expect(view.find('tbody').isVisible()).toBe(true)
  })

  it('shows the trial in a status card that collapses to one line', async () => {
    const view = await mountView()

    const card = view.find('[data-test="status-card"]')
    expect(card.text()).toContain('14-day trial period')
    expect(card.text()).toContain('remaining')
    expect(card.find('[data-test="status-body"]').text()).toContain('INV-0001')
    expect(card.find('[data-test="status-summary"]').exists()).toBe(false)

    await view.find('[data-test="status-toggle"]').trigger('click')

    expect(view.find('[data-test="status-toggle"]').attributes('aria-expanded')).toBe('false')
    expect(view.find('[data-test="status-body"]').isVisible()).toBe(false)
    expect(view.find('[data-test="status-summary"]').text()).toContain('PKR 13,500')
  })

  it('records a payment of the invoice that is owed', async () => {
    const view = await mountView()

    await openActions(view)
    menuItem('record-payment')!.click()
    await flushPromises()

    expect(getPaymentOptions).toHaveBeenCalledWith('inv-1', undefined)
  })

  it('has no Record payment button without the permission', async () => {
    const view = await mountView(undefined, ['read_organizations'])

    await openActions(view)
    expect(menuItem('record-payment')).toBeNull()
    expect(menuItem('buy-extras')).toBeNull()
  })

  it('cannot record a payment when nothing is owed', async () => {
    getOrganization.mockResolvedValue({ ...organization, nextInvoice: null })
    const view = await mountView()

    await openActions(view)
    expect(menuItem('record-payment')!.hasAttribute('data-disabled')).toBe(true)
    expect(menuItem('record-payment')!.textContent).toContain('Nothing is owed')
  })

  it('keeps every action in one menu, with Edit disabled since it is not built yet', async () => {
    const view = await mountView()

    await openActions(view)

    const labels = [...document.body.querySelectorAll('[role="menuitem"]')].map(item => item.firstElementChild?.firstElementChild?.textContent ?? item.textContent?.trim())
    expect(labels).toEqual(['Record payment', 'Buy extras', 'Change plan', 'Edit'])
    expect(menuItem('edit-organization')!.hasAttribute('data-disabled')).toBe(true)
    expect(menuItem('choose-plan')!.hasAttribute('data-disabled')).toBe(false)
  })

  it('offers Buy extras only for an active subscription, and opens its dialog', async () => {
    getOrganization.mockResolvedValue({ ...organization, subscription: { ...organization.subscription!, status: 'Active' } })
    let view = await mountView()
    await openActions(view)
    menuItem('buy-extras')!.click()
    await flushPromises()
    expect(document.body.querySelector('[data-test="buy-extras-dialog"]')).not.toBeNull()

    view.unmount()
    document.body.innerHTML = ''
    getOrganization.mockResolvedValue(organization)
    view = await mountView()
    await openActions(view)
    expect(menuItem('buy-extras')!.hasAttribute('data-disabled')).toBe(true)
    expect(menuItem('buy-extras')!.textContent).toContain('Only for an active subscription')
  })

  it('warns when the organization has no plan', async () => {
    getOrganization.mockResolvedValue({ ...organization, subscription: null, nextInvoice: null, invoiceCount: 0 })
    const view = await mountView()

    expect(view.find('[data-test="no-plan-banner"]').text()).toContain('no plan yet')
    await openActions(view)
    expect(menuItem('choose-plan')).toBeNull()
    expect(view.find('[data-test="status-card"]').text()).toContain('No plan yet')
  })

  it('says why a subscription ended, and shows the plan as ended', async () => {
    getOrganization.mockResolvedValue({
      ...organization,
      subscription: { ...organization.subscription!, status: 'Cancelled', cancellationReason: 'NotPaid' },
      nextInvoice: null,
    })
    const view = await mountView()

    expect(view.find('[data-test="no-plan-banner"]').text()).toContain('This subscription has ended')
    expect(view.find('[data-test="no-plan-banner"]').text()).toContain('Cancelled because the invoice was not paid.')
    expect(view.find('[data-test="status-card"]').text()).toContain('Subscription ended')
    await openActions(view)
    expect(menuItem('choose-plan')).toBeNull()
  })

  it('names the invoice that is owed by its kind', async () => {
    getOrganization.mockResolvedValue({ ...organization, nextInvoice: { ...organization.nextInvoice!, kind: 'Renewal' } })
    const view = await mountView()

    expect(view.find('[data-test="status-body"]').text()).toContain('Renewal invoice')
    expect(view.find('[data-test="status-body"]').text()).not.toContain('First invoice')
  })

  it('lists invoices in a table and loads again from page 1 when the search changes', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    const view = await mountView('invoices')

    expect(listOrganizationInvoices).toHaveBeenLastCalledWith('org-1', expect.objectContaining({ page: 1, size: 10, search: '' }))
    expect(view.find('tbody').text()).toContain('INV-0001')
    expect(view.find('[data-test="gateway-INV-0001"]').text()).toBe('Cash')
    expect(listOrganizationInvoices).toHaveBeenLastCalledWith('org-1', expect.objectContaining({ gateway: [] }))

    await view.find('[data-test="invoice-search"]').setValue('INV-0009')
    await vi.advanceTimersByTimeAsync(400)
    await flushPromises()

    expect(listOrganizationInvoices).toHaveBeenLastCalledWith('org-1', expect.objectContaining({ page: 1, search: 'INV-0009' }))
    expect(view.find('[data-test="invoice-clear-filters"]').exists()).toBe(true)
  })

  it('opens an invoice view-only as the same document as its PDF and downloads it', async () => {
    const view = await mountView('payments')

    await view.find('[data-test="ledger-open-INV-0001"]').trigger('click')
    await flushPromises()

    expect(getOrganizationInvoice).toHaveBeenCalledWith('org-1', 'inv-1')
    const dialog = document.body.querySelector('[data-test="invoice-dialog"]')!
    const sheet = dialog.querySelector('[data-test="invoice-sheet"]')!.textContent!
    expect(sheet).toContain('Teamstack')
    expect(sheet).toContain('INVOICE')
    expect(sheet).toContain('Suites, TimeLinks')
    expect(sheet).toContain('27 Dec 2026 – 26 Jan 2027')
    expect(sheet).toContain('Cash or bank transfer')
    expect(dialog.querySelector('[data-test="invoice-stamp"]')!.textContent).toBe('Open')
    expect(dialog.querySelector('[data-test="invoice-how-to-pay"]')!.textContent).toContain('Contact us at billing@example.com')
    expect(dialog.querySelector('[data-test="invoice-amount-due"]')!.textContent).toContain('PKR 13,500')

    ;(dialog.querySelector('[data-test="invoice-download"]') as HTMLButtonElement).click()
    await flushPromises()

    expect(downloadOrganizationInvoicePdf).toHaveBeenCalledWith('org-1', 'inv-1')
    expect(saveBlob).toHaveBeenCalledWith(expect.any(Blob), 'Invoice-INV-0001.pdf')
  })

  it('shows the ledger with what is still owed as one plain line under it', async () => {
    const view = await mountView('payments')

    expect(listOrganizationLedger).toHaveBeenLastCalledWith('org-1', expect.objectContaining({ page: 1, type: null, period: null }))
    expect(view.find('tbody').text()).toContain('Invoice INV-0001 issued')
    const totals = view.find('[data-test="ledger-totals"]').text()
    expect(totals).toContain('Invoiced PKR 13,500')
    expect(totals).toContain('Paid PKR 0')
    expect(totals).toContain('Balance owed PKR 13,500')
  })

  it('shows users per application, empty for each until they are linked', async () => {
    const view = await mountView('users')

    expect(view.text()).toContain('sara@indus.pk')

    await view.find('[data-test="users-suites"]').trigger('click')

    expect(view.text()).toContain('No Suites users yet')
    expect(view.text()).toContain('Empty until T31, T32')
    expect(view.text()).not.toContain('sara@indus.pk')
  })

  it('shows each application as a card, Suites not linked yet', async () => {
    const view = await mountView('applications')

    const card = view.find('[data-test="application-Suites"]').text()
    expect(card).toContain('In the plan')
    expect(card).toContain('Not linked')
    expect(card).toContain('Never')
  })

  it('keeps the activity log and notes as empty states', async () => {
    const view = await mountView('more')

    expect(view.text()).toContain('No activity recorded yet')

    await view.find('[data-test="more-notes"]').trigger('click')

    expect(view.text()).toContain('No notes yet')
  })
})
