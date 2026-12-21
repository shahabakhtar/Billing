import type { InvoiceDetails, PaymentOptions } from '@/services/invoices'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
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
  dueDate: { originalDueOn: '2026-12-27', latestDueOn: '2027-01-03', canChange: true, canCancel: true, canReissue: true, isExtended: false, extendedDays: 0 },
}

const paid: InvoiceDetails = {
  ...open,
  subscriptionStatus: 'Active',
  invoice: { ...open.invoice, status: 'Paid', statusLabel: 'PAID', amountDue: 0, paidAt: '2026-12-14T00:00:00Z', trialEndsAt: '2026-12-14T00:00:00Z' },
  dueDate: { ...open.dueDate, canChange: false, canCancel: false, canReissue: false },
  payment: {
    amount: 13500, currency: 'PKR', paidAt: '2026-12-14T00:00:00Z', reference: 'TRX-204471', notes: 'Paid into the company account.',
    recordedByName: 'Maya Torres', recordedAt: '2026-12-14T09:00:00Z',
    receipt: { fileName: 'slip.pdf', contentType: 'application/pdf', sizeBytes: 245_760 },
  },
}

const options: PaymentOptions = {
  invoiceId: 'inv-1', number: 'INV-0001', kind: 'First', organizationName: 'Indus Logistics', currency: 'PKR', amount: 13500, interval: 'Monthly',
  earliestDate: '2026-12-13', latestDate: '2026-12-14', paymentDate: '2026-12-14', periodStart: '2026-12-14', periodLastDay: '2027-01-13',
  endsTrial: true, extras: '5 extra Suites users', ownerName: 'Sara Khan',
}

const getInvoice = vi.fn()
const getPaymentOptions = vi.fn()
const recordPayment = vi.fn()
const downloadPaymentReceipt = vi.fn()
const extendDueDate = vi.fn()
const cancelInvoice = vi.fn()
const saveBlob = vi.fn()
const resendInvoiceEmail = vi.fn()
const toast = vi.hoisted(() => ({ success: vi.fn(), error: vi.fn() }))
vi.mock('@/services/invoices', () => ({
  getInvoice: (...args: unknown[]) => getInvoice(...args),
  getPaymentOptions: (...args: unknown[]) => getPaymentOptions(...args),
  recordPayment: (...args: unknown[]) => recordPayment(...args),
  extendDueDate: (...args: unknown[]) => extendDueDate(...args),
  cancelInvoice: (...args: unknown[]) => cancelInvoice(...args),
  downloadInvoicePdf: vi.fn(),
  resendInvoiceEmail: (...args: unknown[]) => resendInvoiceEmail(...args),
  downloadPaymentReceipt: (...args: unknown[]) => downloadPaymentReceipt(...args),
}))
vi.mock('vue-sonner', () => ({ toast }))
vi.mock('@/lib/download', () => ({ saveBlob: (...args: unknown[]) => saveBlob(...args) }))
vi.mock('vue-pdf-embed', () => ({ __esModule: true, default: { props: ['source'], template: '<div data-test="pdf-pages" />' } }))

// Unmounted after each test: a view left mounted breaks once the next test clears the page under its menu.
const mounted: { unmount: () => void }[] = []

async function mountView(permissions = ['read_invoices', 'record_payments', 'extend_invoice_due_date', 'create_invoices']) {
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
  mounted.push(view)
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

type View = Awaited<ReturnType<typeof mountView>>

// The actions past the first two are in the ... menu, which renders into document.body.
async function findAction(view: View, name: string) {
  const trigger = view.find('[data-test="invoice-actions"]')
  if (!document.body.querySelector('[role="menu"]') && trigger.exists()) {
    await trigger.trigger('click')
    await flushPromises()
  }
  return document.body.querySelector<HTMLElement>(`[role="menuitem"][data-test="${name}"]`)
}

async function clickAction(view: View, name: string) {
  ;(await findAction(view, name))!.click()
  await flushPromises()
}

describe('InvoiceView', () => {
  afterEach(() => {
    mounted.splice(0).forEach(view => view.unmount())
  })

  beforeEach(() => {
    setActivePinia(createPinia())
    getInvoice.mockReset().mockResolvedValue(open)
    getPaymentOptions.mockReset().mockResolvedValue(options)
    recordPayment.mockReset().mockResolvedValue(undefined)
    downloadPaymentReceipt.mockReset().mockResolvedValue(new Blob(['pdf']))
    saveBlob.mockReset()
    resendInvoiceEmail.mockReset().mockResolvedValue({ toEmail: 'sara@indus.pk', toName: 'Sara Khan' })
    toast.success.mockReset()
    extendDueDate.mockReset().mockResolvedValue(undefined)
    cancelInvoice.mockReset().mockResolvedValue({ newInvoiceId: 'inv-2', newInvoiceNumber: 'INV-0002' })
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

  describe('extending and cancelling', () => {
    const type = async (selector: string, text: string) => {
      const field = inBody<HTMLTextAreaElement>(selector)!
      field.value = text
      field.dispatchEvent(new Event('input'))
      await flushPromises()
    }

    it('offers both only with their permissions, and only while the invoice can still be changed', async () => {
      let view = await mountView(['read_invoices'])
      expect(await findAction(view, 'extend-due-date')).toBeNull()
      expect(await findAction(view, 'cancel-invoice')).toBeNull()

      getInvoice.mockResolvedValue(paid)
      view = await mountView()
      expect(await findAction(view, 'extend-due-date')).toBeNull()
      expect(await findAction(view, 'cancel-invoice')).toBeNull()
    })

    it('shows each day with the date it gives, and extends with a reason', async () => {
      const view = await mountView()
      await clickAction(view, 'extend-due-date')
      await flushPromises()

      expect(document.body.querySelectorAll('[data-test="extend-dialog"] [role="radio"]')).toHaveLength(7)
      inBody('[data-test="extend-days-5"]')!.click()
      await flushPromises()
      expect(inBody('[data-test="new-due"]')!.textContent).toContain('1 Jan 2027')
      expect(inBody('[data-test="extend-dialog"]')!.textContent).toContain('The trial now ends on 1 Jan 2027')

      await type('[data-test="extend-reason"]', 'The transfer arrives on Wednesday.')
      getInvoice.mockResolvedValue({ ...open, dueDate: { ...open.dueDate, isExtended: true, extendedDays: 5 } })
      inBody('[data-test="extend-dialog"] form')!.dispatchEvent(new Event('submit'))
      await flushPromises()

      expect(extendDueDate).toHaveBeenCalledWith('inv-1', { days: 5, reason: 'The transfer arrives on Wednesday.' })
      expect(getInvoice).toHaveBeenCalledTimes(2)
    })

    it('asks for a reason before extending', async () => {
      const view = await mountView()
      await clickAction(view, 'extend-due-date')
      await flushPromises()

      inBody('[data-test="extend-dialog"] form')!.dispatchEvent(new Event('submit'))
      await flushPromises()

      expect(extendDueDate).not.toHaveBeenCalled()
      expect(inBody('[data-test="extend-reason"]')!.getAttribute('aria-invalid')).toBe('true')
    })

    it('disables extending once it was extended, and says why', async () => {
      getInvoice.mockResolvedValue({ ...open, dueDate: { ...open.dueDate, isExtended: true, extendedDays: 3, extensionReason: 'Waiting for the bank.' } })
      const view = await mountView()

      expect((await findAction(view, 'extend-due-date'))!.hasAttribute('data-disabled')).toBe(true)
      expect(view.find('[data-test="extended-notice"]').text()).toContain('extended by 3 days')
      expect(view.find('[data-test="extended-notice"]').text()).toContain('Waiting for the bank.')
    })

    it('puts a refused day count on its field and keeps the dialog open', async () => {
      extendDueDate.mockRejectedValue(new ApiError(400, 'Validation Failed', 'x', [{ key: 'Days', message: 'The due date of this billing period was already extended.' }]))
      const view = await mountView()
      await clickAction(view, 'extend-due-date')
      await flushPromises()
      await type('[data-test="extend-reason"]', 'Reason.')

      inBody('[data-test="extend-dialog"] form')!.dispatchEvent(new Event('submit'))
      await flushPromises()

      expect(inBody('[data-test="extend-dialog"]')!.textContent).toContain('already extended')
    })

    it('cancels and issues a new invoice on the chosen due date, then opens it', async () => {
      const view = await mountView()
      await clickAction(view, 'cancel-invoice')
      await flushPromises()

      expect(document.body.querySelectorAll('[data-test="new-due-options"] [role="radio"]')).toHaveLength(8)
      expect(inBody('[data-test="issue-effects"]')!.textContent).toContain('The trial now ends on 30 Dec 2026')
      inBody('[data-test="cancel-due-0"]')!.click()
      await flushPromises()
      await type('[data-test="cancel-reason"]', 'The billing address is wrong.')
      inBody('[data-test="cancel-dialog"] form')!.dispatchEvent(new Event('submit'))
      await flushPromises()

      expect(cancelInvoice).toHaveBeenCalledWith('inv-1', { reason: 'The billing address is wrong.', choice: 'IssueNewInvoice', dueOn: '2026-12-27' })
    })

    it('cancels the subscription with the invoice, after a warning', async () => {
      const view = await mountView()
      await clickAction(view, 'cancel-invoice')
      await flushPromises()
      inBody<HTMLInputElement>('[data-test="choice-subscription"]')!.click()
      await flushPromises()

      expect(inBody('[data-test="subscription-warning"]')!.textContent).toContain('This ends the subscription')
      expect(inBody('[data-test="new-due-options"]')).toBeNull()
      await type('[data-test="cancel-reason"]', 'The customer closed the account.')
      getInvoice.mockResolvedValue({ ...open, invoice: { ...open.invoice, status: 'Cancelled' } })
      inBody('[data-test="cancel-dialog"] form')!.dispatchEvent(new Event('submit'))
      await flushPromises()

      expect(cancelInvoice).toHaveBeenCalledWith('inv-1', { reason: 'The customer closed the account.', choice: 'CancelSubscription', dueOn: undefined })
    })

    it('does not offer a new invoice when it cannot be replaced, and asks for a reason', async () => {
      getInvoice.mockResolvedValue({ ...open, dueDate: { ...open.dueDate, canReissue: false } })
      const view = await mountView()
      await clickAction(view, 'cancel-invoice')
      await flushPromises()

      expect(inBody<HTMLInputElement>('[data-test="choice-issue"]')!.disabled).toBe(true)
      expect(inBody<HTMLInputElement>('[data-test="choice-subscription"]')!.checked).toBe(true)
      inBody('[data-test="cancel-dialog"] form')!.dispatchEvent(new Event('submit'))
      await flushPromises()

      expect(cancelInvoice).not.toHaveBeenCalled()
      expect(inBody('[data-test="cancel-reason"]')!.getAttribute('aria-invalid')).toBe('true')
    })

    describe('an extras invoice', () => {
      const extras: InvoiceDetails = {
        ...open,
        subscriptionStatus: 'Active',
        invoice: {
          ...open.invoice, kind: 'Extras', kindLabel: 'Extras invoice', total: 905, amountDue: 905, dueOn: '2027-01-21', payableUntil: '2027-01-21', trialEndsAt: null,
          lines: [{ lineType: 'ExtraUnits', description: 'Suites, extra users, 7 of 31 days', quantity: 5, unitAmount: 181, lineTotal: 905 }],
        },
        dueDate: { ...open.dueDate, canChange: false, canCancel: true, canReissue: false },
      }

      it('can be cancelled with a reason only, and not extended', async () => {
        getInvoice.mockResolvedValue(extras)
        cancelInvoice.mockResolvedValue({})
        const view = await mountView()

        expect(await findAction(view, 'extend-due-date')).toBeNull()
        expect(view.find('[data-test="extras-notice"]').text()).toContain('21 Jan 2027')
        await clickAction(view, 'cancel-invoice')
        await flushPromises()

        expect(inBody('[data-test="choice-issue"]')).toBeNull()
        expect(inBody('[data-test="extras-cancel-effects"]')!.textContent).toContain('The subscription carries on')
        await type('[data-test="cancel-reason"]', 'Bought by mistake.')
        inBody('[data-test="cancel-dialog"] form')!.dispatchEvent(new Event('submit'))
        await flushPromises()

        expect(cancelInvoice).toHaveBeenCalledWith('inv-1', expect.objectContaining({ reason: 'Bought by mistake.', dueOn: undefined }))
      })

      it('says paying it adds the extras and leaves the subscription as it is', async () => {
        getInvoice.mockResolvedValue(extras)
        getPaymentOptions.mockResolvedValue({ ...options, kind: 'Extras', endsTrial: false, periodStart: '2027-01-20', periodLastDay: '2027-01-26' })
        await openDialog()

        const effects = inBody('[data-test="payment-effects"]')!.textContent!
        expect(effects).toContain('can be used from the payment date until the end of this period')
        expect(effects).toContain('The subscription and its dates stay as they are.')
        expect(effects).not.toContain('becomes Active')
      })
    })

    it('says which invoice a replacement replaces', async () => {
      getInvoice.mockResolvedValue({ ...open, dueDate: { ...open.dueDate, replacesNumber: 'INV-0000' } })
      const view = await mountView()

      expect(view.find('[data-test="replaces-notice"]').text()).toContain('replaces INV-0000')
    })
  })

  describe('emailing the invoice again', () => {
    const sent = { toEmail: 'sara@indus.pk', toName: 'Sara Khan', status: 'Sent' as const, queuedAt: '2026-12-13T10:00:00Z', sentAt: '2026-12-13T10:01:00Z' }

    it('offers it on an unpaid invoice and says when it was last emailed', async () => {
      getInvoice.mockResolvedValue({ ...open, lastEmail: sent })
      const view = await mountView()

      expect((await findAction(view, 'resend-email'))!.textContent).toContain('Resend invoice email')
      expect(view.find('[data-test="last-email"]').text()).toContain('Emailed to Sara Khan on')
    })

    it('says send, not resend, when it was never emailed', async () => {
      const view = await mountView()

      expect((await findAction(view, 'resend-email'))!.textContent).toContain('Send invoice email')
      expect(view.find('[data-test="last-email"]').text()).toBe('Not emailed yet.')
    })

    it('is not offered on a paid invoice or without the permission', async () => {
      getInvoice.mockResolvedValue(paid)
      expect(await findAction(await mountView(), 'resend-email')).toBeNull()

      getInvoice.mockResolvedValue(open)
      mounted.splice(0).forEach(view => view.unmount())
      expect(await findAction(await mountView(['read_invoices']), 'resend-email')).toBeNull()
    })

    it('is disabled while an email of the invoice is still waiting to be sent', async () => {
      getInvoice.mockResolvedValue({ ...open, lastEmail: { ...sent, status: 'Pending', sentAt: null } })
      const view = await mountView()

      expect((await findAction(view, 'resend-email'))!.hasAttribute('data-disabled')).toBe(true)
      expect(view.find('[data-test="last-email"]').text()).toBe('Waiting to be sent to Sara Khan.')
    })

    it('sends it in one click, says to whom, and reloads', async () => {
      const view = await mountView()

      await clickAction(view, 'resend-email')
      await flushPromises()

      expect(resendInvoiceEmail).toHaveBeenCalledWith('inv-1')
      expect(toast.success).toHaveBeenCalledWith('INV-0001 emailed to sara@indus.pk')
      expect(getInvoice).toHaveBeenCalledTimes(2)
    })

    it('shows a refusal on the page', async () => {
      resendInvoiceEmail.mockRejectedValue(new ApiError(400, 'Bad Request', 'x', [{ message: 'Only an unpaid invoice can be emailed again.', showToast: false }], false))
      const view = await mountView()

      await clickAction(view, 'resend-email')
      await flushPromises()

      expect(view.find('[data-test="email-error"]').text()).toContain('Only an unpaid invoice can be emailed again.')
    })
  })

  describe('the action buttons', () => {
    it('shows at most two buttons, and puts the rest in the menu with cancelling last', async () => {
      const view = await mountView()

      const buttons = view.findAll('[data-test="invoice-buttons"] > button').map(button => button.attributes('data-test'))
      expect(buttons).toEqual(['download-pdf', 'record-payment', 'invoice-actions'])
      await findAction(view, 'resend-email')
      const items = Array.from(document.body.querySelectorAll<HTMLElement>('[role="menuitem"]')).map(item => item.dataset.test)
      expect(items).toEqual(['resend-email', 'extend-due-date', 'cancel-invoice'])
      expect(document.body.querySelector('[role="menuitem"] svg')).toBeNull()
      expect(document.body.querySelector('[data-test="cancel-invoice"]')!.getAttribute('data-variant')).toBe('destructive')
    })

    it('shows no menu when the user can do nothing more', async () => {
      getInvoice.mockResolvedValue(paid)
      const view = await mountView()

      expect(view.find('[data-test="invoice-actions"]').exists()).toBe(false)
    })
  })
})
