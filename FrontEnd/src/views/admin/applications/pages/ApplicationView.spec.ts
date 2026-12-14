import type { ApplicationDetails, ApplicationFeature } from '@/services/applications'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { TooltipProvider } from '@/components/ui/tooltip'
import { useAuthStore } from '@/stores/auth'
import ApplicationView from './ApplicationView.vue'

const getApplication = vi.fn()
const enableFeature = vi.fn()
vi.mock('@/services/applications', () => ({
  getApplication: (...args: unknown[]) => getApplication(...args),
  enableFeature: (...args: unknown[]) => enableFeature(...args),
  disableFeature: vi.fn(),
  getFeatureHistory: vi.fn().mockResolvedValue([]),
}))

function feature(overrides: Partial<ApplicationFeature> = {}): ApplicationFeature {
  return { id: 'users', code: 'users', name: 'Users', description: '', kind: 'Quota', unitLabel: 'user', isMandatory: false, isDisabled: false, ...overrides }
}

function details(features: ApplicationFeature[]): ApplicationDetails {
  return { id: 'suites', code: 'suites', name: 'Suites', description: 'Office suite', isActive: true, features }
}

async function mountView(permissions: string[]) {
  useAuthStore().user = {
    id: 'me',
    firstName: 'Maya',
    lastName: 'Torres',
    fullName: 'Maya Torres',
    email: 'maya@example.com',
    roleId: 'support',
    defaultLoginPage: '/admin',
    permissions,
  }
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/admin/applications', name: 'applications', component: { render: () => null } },
      { path: '/admin/applications/:id', name: 'application', component: ApplicationView, props: true },
    ],
  })
  await router.push('/admin/applications/suites')
  await router.isReady()
  const view = mount({ render: () => h(TooltipProvider, () => h(ApplicationView, { id: 'suites' })) }, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return view
}

const all = ['read_applications', 'disable_application_features']

describe('ApplicationView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    getApplication.mockReset()
    enableFeature.mockReset()
    document.body.innerHTML = ''
  })

  it('offers Disable only for features that are not mandatory', async () => {
    getApplication.mockResolvedValue(details([feature({ isMandatory: true }), feature({ id: 'export', code: 'export', name: 'Export', kind: 'Boolean' })]))

    const view = await mountView(all)

    expect(view.find('[data-test="disable-users"]').exists()).toBe(false)
    expect(view.find('[data-test="disable-export"]').exists()).toBe(true)
    expect(view.find('[data-test="disabled-summary"]').exists()).toBe(false)
  })

  it('shows Change and Enable for a disabled feature, with a summary', async () => {
    getApplication.mockResolvedValue(details([feature({ isDisabled: true, disabledReason: 'Maintenance', disabledAt: '2026-12-10T09:00:00Z' })]))

    const view = await mountView(all)

    expect(view.find('[data-test="status-users"]').text()).toBe('Disabled')
    expect(view.find('[data-test="change-users"]').exists()).toBe(true)
    expect(view.find('[data-test="enable-users"]').exists()).toBe(true)
    expect(view.find('[data-test="disabled-summary"]').text()).toContain('Users is disabled for every organization')
  })

  it('hides every change for an admin who can only read', async () => {
    getApplication.mockResolvedValue(details([feature(), feature({ id: 'export', code: 'export', name: 'Export', isDisabled: true, disabledReason: 'Incident', disabledAt: '2026-12-10T09:00:00Z' })]))

    const view = await mountView(['read_applications'])

    expect(view.find('[data-test="disable-users"]').exists()).toBe(false)
    expect(view.find('[data-test="change-export"]').exists()).toBe(false)
    expect(view.find('[data-test="enable-export"]').exists()).toBe(false)
    expect(view.find('[data-test="history-export"]').exists()).toBe(true)
  })

  it('shows a child of a disabled parent as off, with its history but no Disable', async () => {
    getApplication.mockResolvedValue(details([
      feature({ id: 'projects', code: 'projects', name: 'Projects', isMandatory: false, isDisabled: true, disabledReason: 'Maintenance', disabledAt: '2026-12-10T09:00:00Z' }),
      feature({ id: 'boards', code: 'boards', name: 'Boards', isMandatory: false, parentFeatureId: 'projects' }),
    ]))

    const view = await mountView(all)

    expect(view.text()).toContain('Off because Projects is off')
    expect(view.find('[data-test="status-boards"]').text()).toBe('Off')
    expect(view.find('[data-test="disable-boards"]').exists()).toBe(false)
    expect(view.find('[data-test="history-boards"]').exists()).toBe(true)
    expect(view.find('[data-test="history-projects"]').exists()).toBe(true)
  })

  it('enables a disabled feature after confirming', async () => {
    getApplication.mockResolvedValue(details([feature({ isDisabled: true, disabledReason: 'Maintenance', disabledAt: '2026-12-10T09:00:00Z' })]))
    enableFeature.mockResolvedValue(details([feature()]))

    const view = await mountView(all)
    await view.find('[data-test="enable-users"]').trigger('click')
    await flushPromises()
    const confirm = [...document.body.querySelectorAll('button')].find(button => button.textContent?.trim() === 'Enable Users')
    confirm!.click()
    await flushPromises()

    expect(enableFeature).toHaveBeenCalledWith('suites', 'users')
    expect(view.find('[data-test="status-users"]').text()).toBe('Enabled')
  })
})
