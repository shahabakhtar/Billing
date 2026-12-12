import type { Application } from '@/services/applications'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import ApplicationsListView from './ApplicationsListView.vue'

const listApplications = vi.fn()
vi.mock('@/services/applications', () => ({
  listApplications: (...args: unknown[]) => listApplications(...args),
}))

function application(overrides: Partial<Application> = {}): Application {
  return { id: 'suites', code: 'suites', name: 'Suites', description: 'Office suite', isActive: true, featureCount: 6, disabledFeatureCount: 0, ...overrides }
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
    permissions: ['read_applications'],
  }
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/admin/applications', name: 'applications', component: ApplicationsListView },
      { path: '/admin/applications/:id', name: 'application', component: { render: () => null } },
    ],
  })
  await router.push('/admin/applications')
  await router.isReady()
  const view = mount({ render: () => h(TooltipProvider, () => h(ApplicationsListView)) }, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return view
}

describe('ApplicationsListView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    listApplications.mockReset()
    document.body.innerHTML = ''
  })

  it('lists applications with feature counts, disabled counts and status', async () => {
    listApplications.mockResolvedValue({
      items: [application({ disabledFeatureCount: 2 }), application({ id: 'time', code: 'timelinks', name: 'TimeLinks', isActive: false })],
      totalItems: 2,
      totalPages: 1,
      pageNumber: 1,
      pageSize: 10,
    })

    const view = await mountView()

    expect(view.text()).toContain('Suites')
    expect(view.text()).toContain('TimeLinks')
    expect(view.find('[data-test="disabled-suites"]').text()).toContain('2')
    const capsules = view.findAll('[data-on]').map(capsule => [capsule.text(), capsule.attributes('data-on')])
    expect(capsules).toContainEqual(['Active', 'true'])
    expect(capsules).toContainEqual(['Inactive', 'false'])
    expect(view.find('[data-test="view-suites"]').attributes('href')).toBe('/admin/applications/suites')
  })
})
