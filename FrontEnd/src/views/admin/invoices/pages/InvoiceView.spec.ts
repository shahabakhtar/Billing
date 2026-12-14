import type { InvoiceDetails, PaymentOptions } from '@/services/invoices'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { ApiError } from '@/api/errors'
import { useAuthStore } from '@/stores/auth'
import InvoiceView from './InvoiceView.vue'

const open: InvoiceDetails = {
  organizationId: 'org-1',
  organizationName: 'Indus Logistics',
  subscriptionStatus: 'Trialing',
  invoice: {
    id: 'inv-1', number: 'INV-0001', kind: 'First', status: 'Open', currency: 'PKR', total: 13500, amountDue: 13500, planName: 'Business',
    periodStart: '2026-12-27', periodLastDay: '2027-01-26', issuedAt: '2026-12-13T10:00:00Z', dueOn: '2026-12-27', payableUntil: '2027-01-26', interval: 'Monthly',
    gatewayName: 'Cash', trialEndsAt: '2026-12-27', startedAt: '2026-12-13T10:00:00Z',
    sellerName: 'Teamstack', sellerAddress: '', sellerEmail: 'billing@example.com', payerName: 'Indus Logistics', payerAddress: '', payerEmail: 'sara@indus.pk',
    statusLabel: 'OPEN', kindLabel: 'First invoice', regionCode: 'ASIA', applications: ['Suites'], payWith: 'Cash or bank transfer', howToPay: 'Pay by bank transfer or in cash.',
    lines: [{ lineType: 'Plan', description: 'Business, monthly', quantity: 1, unitAmount: 13500, lineTotal: 13500 }],
  },
  payment: null,
}

const paid: InvoiceDetails = {
  ...open,
  subscriptionStatus: 'Active',
  invoice: { ...open.invoice, status: 'Paid', statusLabel: 'PAID', amountDue: 0, paidAt: '2026-12-14T00:00:00Z', trialEndsAt: '2026-12-14T00:00:00Z' },
  payment: {
    amount: 13500, currency: 'PKR', paidAt: '2026-12-14T00:00:00Z', reference: 'TRX-204471', notes: 'Paid into the company account.',
    recordedByName: 'Maya Torres', recordedAt: '2026-12-14T09:00:00Z',
    receipt: { fileName: 'slip.pdf', contentType: 'application/pdf', sizeBytes: 245_760 },
  },
}

const options: PaymentOptions = {
  invoiceId: 'inv-1', number: 'INV-0001', organizationName: 'Indus Logistics', currency: 'PKR', amount: 13500, interval: 'Monthly',
  earliestDate: '2026-12-13', latestDate: '2026-12-14', paymentDate: '2026-12-14', periodStart: '2026-12-14', periodLastDay: '2027-01-13',
  endsTrial: true, extras: '5 extra Suites users', ownerName: 'Sara Khan',
}

const getInvoice = vi.fn()
const getPaymentOptions = vi.fn()
const recordPayment = vi.fn()
const downloadPaymentReceipt = vi.fn()
const saveBlob = vi.fn()
vi.mock('@/services/invoices', () => ({
  getInvoice: (...args: unknown[]) => getInvoice(...args),
  getPaymentOptions: (...args: unknown[]) => getPaymentOptions(...args),
  recordPayment: (...args: unknown[]) => recordPayment(...args),
  downloadInvoicePdf: vi.fn(),
  downloadPaymentReceipt: (...args: unknown[]) => downloadPaymentReceipt(...args),
}))
vi.mock('@/lib/download', () => ({ saveBlob: (...args: unknown[]) => saveBlob(...args) }))
vi.mock('vue-pdf-embed', () => ({ __esModule: true, default: { props: ['source'], template: '<div data-test="pdf-pages" />' } }))

async function mountView(permissions = ['read_invoices', 'record_payments']) {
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
  await router.push('/admin/invoices/inv-1')
  await router.isReady()
  const view = mount(InvoiceView, { props: { id: 'inv-1' }, global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return view
}

// The dialog is rendered outside the view, in the body.
const inBody = <T extends Element = HTMLElement>(selector: string) => document.body.querySelector<T>(selector)

async function openDialog() {
  const view = await mountView()
  await view.find('[data-test="record-payment"]').trigger('click')
  await flushPromises()
  return view
}

async function submit() {
  inBody('form')!.dispatchEvent(new Event('submit'))
  await flushPromises()
}

describe('InvoiceView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    getInvoice.mockReset().mockResolvedValue(open)
    getPaymentOptions.mockReset().mockResolvedValue(options)
    recordPayment.mockReset().mockResolvedValue(undefined)
    downloadPaymentReceipt.mockReset().mockResolvedValue(new Blob(['pdf']))
    saveBlob.mockReset()
    // jsdom has no object URLs.
    URL.createObjectURL = vi.fn(() => 'blob:preview')
    URL.revokeObjectURL = vi.fn()
    document.body.innerHTML = ''
  })

  it('shows what is owed on an open invoice', async () => {
    const view = await mountView()

    expect(view.find('[data-test="invoice-status"]').text()).toBe('Open')
    expect(view.find('[data-test="payment-card"]').text()).toContain('PKR 13,500')
    expect(view.find('[data-test="payment-card"]').text()).toContain('Trialing')
  })

  it('offers no recording without the permission', async () => {
    const view = await mountView(['read_invoices'])

    expect(view.find('[data-test="record-payment"]').exists()).toBe(false)
  })

  it('shows how a paid invoice was paid, and opens its receipt in the viewer', async () => {
    getInvoice.mockResolvedValue(paid)
    const view = await mountView()

    const card = view.find('[data-test="payment-card"]').text()
    expect(card).toContain('TRX-204471')
    expect(card).toContain('Maya Torres')
    expect(card).toContain('240 KB')
    expect(view.find('[data-test="record-payment"]').exists()).toBe(false)

    // A PDF is only fetched once it is opened.
    expect(downloadPaymentReceipt).not.toHaveBeenCalled()
    await view.find('[data-test="file-view"]').trigger('click')
    await vi.waitFor(() => expect(inBody('[data-test="pdf-pages"]')).not.toBeNull())

    inBody('[data-test="viewer-download"]')!.click()
    expect(saveBlob).toHaveBeenCalledWith(expect.any(Blob), 'slip.pdf')
  })

  it('shows an image receipt as a picture and zooms it on a click', async () => {
    getInvoice.mockResolvedValue({ ...paid, payment: { ...paid.payment!, receipt: { fileName: 'slip.png', contentType: 'image/png', sizeBytes: 2048 } } })
    downloadPaymentReceipt.mockResolvedValue(new Blob(['png'], { type: 'image/png' }))
    const view = await mountView()

    expect(view.find('[data-test="receipt"] img').attributes('src')).toBe('blob:preview')

    await view.find('[data-test="file-view"]').trigger('click')
    await flushPromises()
    const picture = inBody('[data-test="viewer-image"]')!
    picture.click()
    await flushPromises()

    expect(picture.style.transform).toBe('scale(2.5)')
    expect(downloadPaymentReceipt).toHaveBeenCalledTimes(1)
  })

  it('previews a chosen receipt at once, before anything is recorded', async () => {
    await openDialog()
    const input = inBody<HTMLInputElement>('[data-test="file-input"]')!
    Object.defineProperty(input, 'files', { value: [new File(['png'], 'slip.png', { type: 'image/png' })], configurable: true })
    input.dispatchEvent(new Event('change'))
    await flushPromises()

    expect(inBody('[data-test="file-chosen"] img')).not.toBeNull()

    inBody('[data-test="file-view"]')!.click()
    await flushPromises()

    expect(inBody('[data-test="viewer-image"]')).not.toBeNull()
    expect(inBody('[data-test="record-payment-dialog"]')).not.toBeNull()
    expect(recordPayment).not.toHaveBeenCalled()
  })

  it('says what recording will do, then records and reloads', async () => {
    await openDialog()

    const effects = inBody('[data-test="payment-effects"]')!.textContent!
    expect(effects).toContain('the trial ends')
    expect(effects).toContain('The 5 extra Suites users can be used.')
    expect(effects).toContain('Sara Khan is emailed')

    getInvoice.mockResolvedValue(paid)
    await submit()

    expect(recordPayment).toHaveBeenCalledWith('inv-1', { paymentDate: '2026-12-14', reference: '', notes: '', receipt: null })
    expect(getInvoice).toHaveBeenCalledTimes(2)
  })

  it('puts a refused reference on its field and keeps the dialog open', async () => {
    recordPayment.mockRejectedValue(new ApiError(400, 'Validation Failed', 'used', [{ key: 'Reference', message: 'This reference number is already on another payment.' }]))
    await openDialog()

    await submit()

    expect(inBody('[data-test="payment-reference"]')!.getAttribute('aria-invalid')).toBe('true')
    expect(inBody('[data-test="record-payment-dialog"]')!.textContent).toContain('This reference number is already on another payment.')
  })

  it('refuses a receipt over 5 MB before sending it', async () => {
    await openDialog()
    const input = inBody<HTMLInputElement>('[data-test="file-input"]')!
    const big = new File([new Uint8Array(5 * 1024 * 1024 + 1)], 'scan.pdf')
    Object.defineProperty(input, 'files', { value: [big], configurable: true })
    input.dispatchEvent(new Event('change'))
    await flushPromises()

    await submit()

    expect(recordPayment).not.toHaveBeenCalled()
    expect(inBody('[data-test="record-payment-dialog"]')!.textContent).toContain('The file must be 5 MB or smaller.')
  })
})
