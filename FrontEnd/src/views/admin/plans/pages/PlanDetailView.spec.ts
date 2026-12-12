import type { PlanDetails, PlanPrices } from '@/services/plans'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import PlanDetailView from './PlanDetailView.vue'

const getPlan = vi.fn()
vi.mock('@/services/plans', () => ({
  getPlan: (...args: unknown[]) => getPlan(...args),
  getPlanPrices: vi.fn().mockResolvedValue({ planId: 'p', status: 'Published', isActive: true, rowVersion: 1, prices: [], regions: [], extraFeatures: [] } satisfies PlanPrices),
  getPublishCheck: vi.fn().mockResolvedValue(null),
  listPlanOrganizations: vi.fn().mockResolvedValue({ items: [], totalCount: 0, pageNumber: 1, pageSize: 10 }),
  cancelScheduledPublish: vi.fn(),
  deletePlan: vi.fn(),
  publishPlan: vi.fn(),
  schedulePublish: vi.fn(),
  switchPlanOn: vi.fn(),
  switchPriceOn: vi.fn(),
}))

function plan(isUnrestricted: boolean): PlanDetails {
  return {
    id: 'p', code: isUnrestricted ? 'UNRESTRICTED' : 'BUSINESS', name: isUnrestricted ? 'Unrestricted' : 'Business', description: '',
    interval: 'Yearly', isActive: true, isPublic: false, isUnrestricted, hasSubscriptions: false, currentSubscriptionCount: 0,
    createdAt: '2026-12-01T00:00:00Z', rowVersion: 1,
    currentVersion: { id: 'v', versionNumber: 1, status: 'Published', publishedAt: '2026-12-01T00:00:00Z', trialDays: 0, seatBillingModel: 'SeatBundle', applications: [], prices: [] },
  }
}

async function mountView() {
  useAuthStore().user = {
    id: 'me', firstName: 'Maya', lastName: 'Torres', fullName: 'Maya Torres', email: 'maya@example.com', roleId: 'owner', defaultLoginPage: '/admin',
    permissions: ['read_plans', 'update_plans', 'publish_plans', 'delete_plans'],
  }
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/admin/plans', name: 'plans', component: { render: () => null } },
      { path: '/admin/plans/:id', name: 'plan', component: PlanDetailView, props: true },
      { path: '/admin/plans/:id/edit', name: 'plan-edit', component: { render: () => null } },
    ],
  })
  await router.push('/admin/plans/p')
  await router.isReady()
  const view = mount(PlanDetailView, { props: { id: 'p' }, global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return view
}

describe('PlanDetailView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    getPlan.mockReset()
    document.body.innerHTML = ''
  })

  it('shows the Unrestricted plan read-only, without any action', async () => {
    getPlan.mockResolvedValue(plan(true))

    const view = await mountView()

    expect(view.find('[data-test="internal-plan"]').text()).toBe('Internal')
    expect(view.find('[data-test="internal-note"]').exists()).toBe(true)
    expect(view.find('[data-test="edit-plan"]').exists()).toBe(false)
    expect(view.find('[data-test="plan-switch-off"]').exists()).toBe(false)
  })

  it('keeps Edit and Switch off for any other published plan', async () => {
    getPlan.mockResolvedValue(plan(false))

    const view = await mountView()

    expect(view.find('[data-test="internal-plan"]').exists()).toBe(false)
    expect(view.find('[data-test="edit-plan"]').exists()).toBe(true)
    expect(view.find('[data-test="plan-switch-off"]').exists()).toBe(true)
  })
})
