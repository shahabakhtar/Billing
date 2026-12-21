import type { PlanOptionsPage } from '@/services/organizations'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { ApiError } from '@/api/errors'
import { useAuthStore } from '@/stores/auth'
import OrganizationCreateView from './OrganizationCreateView.vue'

const plansPage: PlanOptionsPage = {
  region: { id: 'asia', code: 'ASIA', name: 'Asia', currency: 'PKR', isActive: true, isDefault: false },
  items: [{
    id: 'business', name: 'Business', description: 'For growing teams', interval: 'Monthly', isPublic: true, isUnrestricted: false,
    trialDays: 14, seatBillingModel: 'SeatBundle', priceId: 'price', currency: 'PKR', amount: 9500, gatewayName: 'Cash', isCash: true,
    applications: [{
      applicationId: 'suites',
      name: 'Suites',
      features: [{ applicationFeatureId: 'users', code: 'users', name: 'Users', kind: 'Quota', unitLabel: 'users', isUnlimited: false, quantity: 10, maxAdditionalQuantity: 20, additionalQuantityStep: 5, extraPackAmount: 800 }],
    }],
  }],
  totalItems: 1,
  pageNumber: 1,
  pageSize: 10,
  totalPages: 1,
}

const createOrganization = vi.fn()
const checkOwnerEmail = vi.fn()
const listPlanOptions = vi.fn()
vi.mock('@/services/organizations', () => ({
  createOrganization: (...args: unknown[]) => createOrganization(...args),
  checkOwnerEmail: (...args: unknown[]) => checkOwnerEmail(...args),
  listPlanOptions: (...args: unknown[]) => listPlanOptions(...args),
}))
vi.mock('@/services/regions', () => ({
  lookupAllCountries: vi.fn().mockResolvedValue({ items: [{ code: 'PK', name: 'Pakistan', regionId: 'asia', regionName: 'Asia' }], totalItems: 1 }),
}))
vi.mock('vue-sonner', () => ({ toast: { success: vi.fn(), error: vi.fn() } }))

async function mountView() {
  useAuthStore().user = {
    id: 'me', firstName: 'Maya', lastName: 'Torres', fullName: 'Maya Torres', email: 'maya@example.com', roleId: 'owner', defaultLoginPage: '/admin',
    permissions: ['read_organizations', 'create_organizations'],
  }
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/admin/organizations', name: 'organizations', component: { render: () => null } },
      { path: '/admin/organizations/new', name: 'organization-create', component: OrganizationCreateView },
      { path: '/admin/organizations/:id', name: 'organization', component: { render: () => null } },
    ],
  })
  await router.push('/admin/organizations/new')
  await router.isReady()
  const view = mount(OrganizationCreateView, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return { view, router }
}

const settle = async () => {
  await new Promise(resolve => setTimeout(resolve, 450))
  await flushPromises()
}

async function fillUpToReview(view: Awaited<ReturnType<typeof mountView>>['view']) {
  await view.find('[data-test="org-name"]').setValue('Indus Logistics')
  await view.find('[data-test="org-country-PK"]').trigger('click')
  await view.find('[data-test="next"]').trigger('click')
  await flushPromises()
  await view.find('[data-test="org-size-From11To50"]').trigger('click')
  await view.find('[data-test="org-industry-SoftwareAndIt"]').trigger('click')
  await view.find('[data-test="next"]').trigger('click')
  await flushPromises()
  await view.find('[data-test="owner-email"]').setValue('sara@indus.pk')
  await settle()
  await view.find('[data-test="owner-first-name"]').setValue('Sara')
  await view.find('[data-test="owner-last-name"]').setValue('Khan')
  await view.find('[data-test="next"]').trigger('click')
  await flushPromises()
  await view.find('[data-test="plan-option-Business"]').trigger('click')
  await flushPromises()
  await view.find('[data-test="more-users"]').trigger('click')
  await view.find('[data-test="next"]').trigger('click')
  await flushPromises()
}

describe('OrganizationCreateView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    createOrganization.mockReset()
    checkOwnerEmail.mockReset().mockResolvedValue({ status: 'Free', ownedOrganizations: 0 })
    listPlanOptions.mockReset().mockResolvedValue(plansPage)
    document.body.innerHTML = ''
  })

  it('fetches the plans again for every filter change and search, from page 1', async () => {
    const { view } = await mountView()
    await view.find('[data-test="org-name"]').setValue('Indus Logistics')
    await view.find('[data-test="org-country-PK"]').trigger('click')
    await view.find('[data-test="step-about"]').trigger('click')
    await flushPromises()
    await view.find('[data-test="org-size-From11To50"]').trigger('click')
    await view.find('[data-test="org-industry-SoftwareAndIt"]').trigger('click')
    await view.find('[data-test="next"]').trigger('click')
    await flushPromises()
    await view.find('[data-test="owner-email"]').setValue('sara@indus.pk')
    await settle()
    await view.find('[data-test="owner-first-name"]').setValue('Sara')
    await view.find('[data-test="owner-last-name"]').setValue('Khan')
    await view.find('[data-test="next"]').trigger('click')
    await flushPromises()

    expect(listPlanOptions).toHaveBeenLastCalledWith('PK', { page: 1, size: 10, search: '', interval: null, seatBillingModel: null, hasTrial: null })

    await view.find('[data-test="filter-Billing"]').trigger('click')
    await flushPromises()
    const yearly = [...document.body.querySelectorAll<HTMLElement>('[role="menuitemradio"]')].find(item => item.textContent?.includes('Yearly'))
    yearly!.click()
    await flushPromises()
    expect(listPlanOptions).toHaveBeenLastCalledWith('PK', expect.objectContaining({ page: 1, interval: 'Yearly' }))

    await view.find('[data-test="filter-Trial"]').trigger('click')
    await flushPromises()
    const withTrial = [...document.body.querySelectorAll<HTMLElement>('[role="menuitemradio"]')].find(item => item.textContent?.includes('With trial'))
    withTrial!.click()
    await flushPromises()
    expect(listPlanOptions).toHaveBeenLastCalledWith('PK', expect.objectContaining({ interval: 'Yearly', hasTrial: true }))

    await view.find('[data-test="plan-search"]').setValue('suites')
    await new Promise(resolve => setTimeout(resolve, 350))
    await flushPromises()
    expect(listPlanOptions).toHaveBeenLastCalledWith('PK', expect.objectContaining({ search: 'suites', hasTrial: true }))
    expect(listPlanOptions).toHaveBeenCalledTimes(4)
  })

  it('stops on the first step until the name and country are given', async () => {
    const { view } = await mountView()

    await view.find('[data-test="next"]').trigger('click')
    await flushPromises()

    expect(view.find('[data-test="step-organization"]').attributes('aria-current')).toBe('step')
    expect(view.text()).toContain('Enter the organization\'s name.')
    expect(view.text()).toContain('Choose a country.')
    expect(view.find('[data-test="org-name"]').attributes('aria-invalid')).toBe('true')
    expect(view.find('[data-test="org-country-search"]').attributes('aria-invalid')).toBe('true')
    expect(document.activeElement).toBe(view.find('[data-test="org-name"]').element)
  })

  it('walks the six steps, reviews the plan and extras, and creates the organization', async () => {
    createOrganization.mockResolvedValue({ id: 'org-1', invoiceTotal: 13500, invoiceNumber: 'INV-0001', currency: 'PKR', dueOn: '2026-12-27' })
    const { view, router } = await mountView()

    await fillUpToReview(view)

    expect(view.find('[data-test="review-plan"]').text()).toContain('14 days')
    expect(view.find('[data-test="review-extras"]').text()).toContain('Suites users: +5')
    expect(view.find('[data-test="review-invoice"]').text()).toContain('PKR 10,300')

    await view.find('[data-test="create"]').trigger('click')
    await flushPromises()

    expect(createOrganization).toHaveBeenCalledWith(expect.objectContaining({
      name: 'Indus Logistics',
      countryCode: 'PK',
      companySize: 'From11To50',
      industry: 'SoftwareAndIt',
      owner: { firstName: 'Sara', lastName: 'Khan', email: 'sara@indus.pk' },
      planId: 'business',
      extras: [{ applicationFeatureId: 'users', quantity: 5 }],
    }))
    expect(router.currentRoute.value.name).toBe('organization')
  })

  it('lets the extras be typed, and marks a value the plan doesn\'t allow at once', async () => {
    const { view } = await mountView()
    await fillUpToReview(view)
    await view.find('[data-test="step-extras"]').trigger('click')
    await flushPromises()
    const box = () => view.find('[data-test="extra-users"]')

    await box().setValue('7')
    await flushPromises()

    expect(box().attributes('aria-invalid')).toBe('true')
    expect(view.text()).toContain('Buy in packs of 5')
    await view.find('[data-test="next"]').trigger('click')
    await flushPromises()
    expect(view.find('[data-test="step-extras"]').attributes('aria-current')).toBe('step')

    await box().setValue('10')
    await flushPromises()
    expect(box().attributes('aria-invalid')).toBeUndefined()
    await view.find('[data-test="next"]').trigger('click')
    await flushPromises()
    expect(view.find('[data-test="review-extras"]').text()).toContain('Suites users: +10')
  })

  it('takes a refused owner email back to the owner step, on the email field', async () => {
    createOrganization.mockRejectedValue(new ApiError(400, 'Bad request', 'Request failed', [{ key: 'Owner.Email', message: 'This email was used for another account at the same moment. Try again.' }]))
    const { view } = await mountView()

    await fillUpToReview(view)
    await view.find('[data-test="create"]').trigger('click')
    await flushPromises()

    expect(view.find('[data-test="step-owner"]').attributes('aria-current')).toBe('step')
    expect(view.find('#owner-email-message').text()).toContain('used for another account')
  })

  it('shows an existing user as the owner instead of asking for names', async () => {
    checkOwnerEmail.mockResolvedValue({ status: 'OrganizationUser', firstName: 'Sara', lastName: 'Khan', ownedOrganizations: 2 })
    const { view } = await mountView()

    await view.find('[data-test="org-name"]').setValue('Indus Logistics')
    await view.find('[data-test="org-country-PK"]').trigger('click')
    await view.find('[data-test="step-about"]').trigger('click')
    await flushPromises()
    await view.find('[data-test="org-size-From11To50"]').trigger('click')
    await view.find('[data-test="org-industry-SoftwareAndIt"]').trigger('click')
    await view.find('[data-test="next"]').trigger('click')
    await flushPromises()
    await view.find('[data-test="owner-email"]').setValue('sara@indus.pk')
    await settle()

    expect(view.find('[data-test="owner-existing"]').text()).toContain('They own 2 organizations')
    expect(view.find('[data-test="owner-first-name"]').exists()).toBe(false)
  })
})
