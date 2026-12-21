import type { OrganizationDetails, PlanOptionsPage, UnusedAmountPreview } from '@/services/organizations'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { formatMoney } from '@/lib/format/money'
import { useAuthStore } from '@/stores/auth'
import OrganizationChoosePlanView from './OrganizationChoosePlanView.vue'

const activeOrganization: OrganizationDetails = {
  id: 'org-1', name: 'Indus Logistics', slug: 'indus-logistics', isActive: true, createdAt: '2026-12-13T10:00:00Z', trialUsedAt: '2026-12-13T10:00:00Z',
  legalName: '', registrationNumber: '', email: '', phoneNumber: '', website: '', countryCode: 'PK', countryName: 'Pakistan',
  companySize: 'From11To50', industry: 'SoftwareAndIt', currency: 'PKR', timeZone: 'UTC', dateFormat: 'dd MMM yyyy',
  users: [{ id: 'u1', firstName: 'Sara', lastName: 'Khan', email: 'sara@indus.pk', isOwner: true, addedAt: '2026-12-13T10:00:00Z' }],
  subscription: {
    id: 's1', status: 'Active', planId: 'business', planName: 'Business', isUnrestricted: false, versionNumber: 1, interval: 'Monthly',
    regionName: 'Asia', gatewayName: 'Cash', currency: 'PKR', amount: 9500, startedAt: '2026-12-01T10:00:00Z',
    currentPeriodStart: '2026-12-01', currentPeriodLastDay: '2026-12-31', trialEndsAt: null,
    applications: [{ applicationId: 'suites', name: 'Suites', features: [] }],
  },
  nextInvoice: null,
  invoiceCount: 1,
  applications: [{ applicationId: 'suites', name: 'Suites', inPlan: true, canLink: true }],
}

const plansPage: PlanOptionsPage = {
  region: { id: 'asia', code: 'ASIA', name: 'Asia', currency: 'PKR', isActive: true, isDefault: false },
  items: [{
    id: 'growth', name: 'Growth', description: 'For bigger teams', interval: 'Monthly', isPublic: true, isUnrestricted: false,
    trialDays: 0, seatBillingModel: 'SeatBundle', priceId: 'price', currency: 'PKR', amount: 9500, gatewayName: 'Cash', isCash: true,
    applications: [{ applicationId: 'suites', name: 'Suites', features: [] }],
  }],
  totalItems: 1,
  pageNumber: 1,
  pageSize: 10,
  totalPages: 1,
}

const preview: UnusedAmountPreview = {
  currency: 'PKR',
  total: 3000,
  lines: [
    { description: 'Business plan', invoiceNumber: 'INV-0001', invoiceKind: 'First', periodStart: '2026-12-01', periodLastDay: '2026-12-31', amount: 9500, remainingDays: 10, periodDays: 31, credit: 3000 },
  ],
}

const getOrganization = vi.fn()
const previewUnusedAmount = vi.fn()
const checkPlanFit = vi.fn()
const choosePlan = vi.fn()
const listPlanOptions = vi.fn()
vi.mock('@/services/organizations', async () => {
  const actual = await vi.importActual<typeof import('@/services/organizations')>('@/services/organizations')
  return {
    ...actual,
    getOrganization: (...args: unknown[]) => getOrganization(...args),
    previewUnusedAmount: (...args: unknown[]) => previewUnusedAmount(...args),
    checkPlanFit: (...args: unknown[]) => checkPlanFit(...args),
    choosePlan: (...args: unknown[]) => choosePlan(...args),
    listPlanOptions: (...args: unknown[]) => listPlanOptions(...args),
  }
})

async function mountView() {
  useAuthStore().user = {
    id: 'me', firstName: 'Maya', lastName: 'Torres', fullName: 'Maya Torres', email: 'maya@example.com', roleId: 'owner', defaultLoginPage: '/admin',
    permissions: ['read_organizations', 'create_organizations'],
  }
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/admin/organizations/:id', name: 'organization', component: { render: () => null } },
      { path: '/admin/organizations/:id/choose-plan', name: 'organization-choose-plan', component: OrganizationChoosePlanView, props: true },
    ],
  })
  await router.push('/admin/organizations/org-1/choose-plan')
  await router.isReady()
  const view = mount(OrganizationChoosePlanView, { props: { id: 'org-1' }, global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return view
}

describe('organizationChoosePlanView', () => {
  beforeEach(() => {
    // The fit check waits 300 ms. With real timers, one test's check could run during the next test.
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    setActivePinia(createPinia())
    getOrganization.mockReset().mockResolvedValue(activeOrganization)
    previewUnusedAmount.mockReset().mockResolvedValue(preview)
    checkPlanFit.mockReset().mockResolvedValue({ errors: [] })
    listPlanOptions.mockReset().mockResolvedValue(plansPage)
    choosePlan.mockReset()
    document.body.innerHTML = ''
  })
  afterEach(() => {
    vi.useRealTimers()
  })

  it('shows the unused amount once a plan is chosen, and discounts it off the total', async () => {
    const view = await mountView()
    await view.find('[data-test="plan-option-Growth"]').trigger('click')
    await flushPromises()

    const breakdown = view.find('[data-test="unused-amount"]')
    expect(breakdown.exists()).toBe(true)
    expect(breakdown.text()).toContain('Business plan')
    expect(breakdown.text()).toContain('INV-0001')
    expect(breakdown.text()).toContain(formatMoney(3000, 'PKR'))
    expect(view.text()).toContain('Due now')
    expect(view.text()).toContain(formatMoney(6500, 'PKR'))

    await view.find('[data-test="open-calculation"]').trigger('click')
    await flushPromises()
    const dialog = document.body.querySelector('[data-test="calculation-dialog"]')
    expect(dialog?.textContent).toContain('Invoice calculation')
    expect(dialog?.textContent).toContain('10 of 31 days left')
    expect(dialog?.textContent).toContain(formatMoney(6500, 'PKR'))
  })

  it('does not show the unused amount when the preview has no lines', async () => {
    previewUnusedAmount.mockResolvedValue({ currency: null, total: 0, lines: [] })
    const view = await mountView()
    await view.find('[data-test="plan-option-Growth"]').trigger('click')
    await flushPromises()

    expect(view.find('[data-test="unused-amount"]').exists()).toBe(false)
    expect(view.text()).not.toContain('Due now')
  })

  describe('fit check', () => {
    async function chooseGrowth() {
      const view = await mountView()
      await view.find('[data-test="plan-option-Growth"]').trigger('click')
      await vi.advanceTimersByTimeAsync(300)
      await flushPromises()
      return view
    }

    it('lists what does not fit, and does not submit', async () => {
      checkPlanFit.mockResolvedValue({ errors: ['Users: 35 in use, but this plan allows at most 30.'] })
      const view = await chooseGrowth()
      expect(view.find('[data-test="fit-errors"]').text()).toContain('35 in use')

      await view.find('textarea').setValue('Wants a smaller plan')
      await view.find('form').trigger('submit')
      expect(choosePlan).not.toHaveBeenCalled()
    })

    it('shows when the usage can not be checked, and checks again', async () => {
      checkPlanFit.mockRejectedValueOnce(new Error('Network'))
      const view = await chooseGrowth()
      expect(view.find('[data-test="fit-failure"]').text()).toContain('Couldn\'t check whether this plan fits')

      await view.find('[data-test="fit-retry"]').trigger('click')
      await flushPromises()
      expect(checkPlanFit).toHaveBeenCalledTimes(2)
      expect(view.find('[data-test="fit-failure"]').exists()).toBe(false)
    })
  })
})
