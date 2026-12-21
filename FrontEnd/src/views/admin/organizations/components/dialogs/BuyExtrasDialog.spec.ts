import type { ExtrasOptions } from '@/services/organizations'
import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/api/errors'
import BuyExtrasDialog from './BuyExtrasDialog.vue'

const getExtrasOptions = vi.fn()
const buyExtras = vi.fn()
vi.mock('@/services/organizations', () => ({
  getExtrasOptions: (...args: unknown[]) => getExtrasOptions(...args),
  buyExtras: (...args: unknown[]) => buyExtras(...args),
}))
vi.mock('vue-router', () => ({ RouterLink: { props: ['to'], template: '<a><slot /></a>' } }))

function options(overrides: Partial<ExtrasOptions> = {}): ExtrasOptions {
  return {
    currency: 'PKR',
    periodStart: '2026-12-27',
    periodLastDay: '2027-01-26',
    daysLeft: 7,
    periodDays: 31,
    usageAvailable: true,
    features: [{
      applicationFeatureId: 'users',
      applicationName: 'Suites',
      label: 'users',
      included: 10,
      held: 5,
      moreAllowed: 10,
      step: 5,
      fullPackAmount: 800,
      packAmount: 181,
      usage: 17,
    }],
    ...overrides,
  }
}

const body = () => document.body
const el = <T extends Element>(selector: string) => body().querySelector<T>(selector)!

async function mountDialog() {
  const view = mount(BuyExtrasDialog, { props: { open: true, organizationId: 'org-1', organizationName: 'Indus' }, attachTo: document.body })
  await flushPromises()
  return view
}

async function click(selector: string) {
  el<HTMLButtonElement>(selector).click()
  await flushPromises()
}

describe('BuyExtrasDialog', () => {
  beforeEach(() => {
    getExtrasOptions.mockReset()
    buyExtras.mockReset()
    document.body.innerHTML = ''
  })

  it('shows each extra with its usage against the limit, and the days left', async () => {
    getExtrasOptions.mockResolvedValue(options())

    await mountDialog()

    expect(el('[data-test="extras-period"]').textContent).toContain('7 of 31 days left')
    expect(el('[data-test="extra-usage"]').textContent).toContain('17 in use, limit 15')
    expect(el('[data-test="extra-usage"]').className).toContain('text-warning-fg')
  })

  it('changes whole packs, never past what the plan still allows', async () => {
    getExtrasOptions.mockResolvedValue(options())
    await mountDialog()

    await click('[data-test="extra-more"]')
    await click('[data-test="extra-more"]')

    expect(el('[data-test="extra-quantity"]').textContent).toBe('10')
    expect(el<HTMLButtonElement>('[data-test="extra-more"]').disabled).toBe(true)
    // 10 users are 2 packs of 5 at 181 a pack.
    expect(el('[data-test="extras-total"]').textContent).toContain('362')
  })

  it('asks for at least one pack before issuing anything', async () => {
    getExtrasOptions.mockResolvedValue(options())
    await mountDialog()

    await click('[data-test="buy-extras-submit"]')

    expect(el('[data-test="extras-error"]').textContent).toContain('Choose at least one pack')
    expect(buyExtras).not.toHaveBeenCalled()
  })

  it('sends the chosen packs and tells the page', async () => {
    getExtrasOptions.mockResolvedValue(options())
    buyExtras.mockResolvedValue({ invoiceId: 'inv-1', invoiceNumber: 'INV-2027-000014', currency: 'PKR', total: 905, dueOn: '2027-01-21' })
    const view = await mountDialog()

    await click('[data-test="extra-more"]')
    await click('[data-test="buy-extras-submit"]')

    expect(buyExtras).toHaveBeenCalledWith('org-1', [{ applicationFeatureId: 'users', quantity: 5 }])
    expect(view.emitted('bought')).toHaveLength(1)
    expect(view.emitted('close')).toHaveLength(1)
  })

  it('when another extras invoice is open, says so and offers nothing to buy', async () => {
    getExtrasOptions.mockResolvedValue(options({ blockedMessage: 'An extras invoice is already waiting to be paid.', openInvoiceId: 'inv-0', openInvoiceNumber: 'INV-2027-000013' }))

    await mountDialog()

    expect(el('[data-test="extras-blocked"]').textContent).toContain('INV-2027-000013')
    expect(el<HTMLButtonElement>('[data-test="extra-more"]').disabled).toBe(true)
    expect(el('[data-test="buy-extras-submit"]')).toBeNull()
  })

  it('shows a refusal about the extras next to them', async () => {
    getExtrasOptions.mockResolvedValue(options())
    buyExtras.mockRejectedValue(new ApiError(400, 'Bad request', 'This plan allows at most 0 more extra Suites users.', [{ key: 'Extras', message: 'This plan allows at most 0 more extra Suites users.' }], false))
    const view = await mountDialog()

    await click('[data-test="extra-more"]')
    await click('[data-test="buy-extras-submit"]')

    expect(el('[data-test="extras-error"]').textContent).toContain('at most 0 more')
    expect(view.emitted('bought')).toBeUndefined()
  })
})
