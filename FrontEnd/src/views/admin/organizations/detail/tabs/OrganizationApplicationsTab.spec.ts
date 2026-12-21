import type { OrganizationApplication } from '@/services/organizations'
import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import OrganizationApplicationsTab from './OrganizationApplicationsTab.vue'

const getSuitesUsage = vi.fn()
const syncSuites = vi.fn()
vi.mock('@/services/organizations', () => ({
  getSuitesUsage: (...args: unknown[]) => getSuitesUsage(...args),
  syncSuites: (...args: unknown[]) => syncSuites(...args),
}))
vi.mock('vue-sonner', () => ({ toast: { success: vi.fn(), error: vi.fn() } }))

function suites(overrides: Partial<OrganizationApplication> = {}): OrganizationApplication {
  return { applicationId: 'suites', name: 'Suites', inPlan: true, canLink: true, ...overrides }
}

const timeLinks: OrganizationApplication = { applicationId: 'timelinks', name: 'TimeLinks', inPlan: false, canLink: false }

async function mountTab(applications: OrganizationApplication[], canManage = true) {
  const view = mount(OrganizationApplicationsTab, { props: { organizationId: 'org-1', applications, canManage } })
  await flushPromises()
  return view
}

describe('OrganizationApplicationsTab', () => {
  beforeEach(() => {
    getSuitesUsage.mockReset()
    syncSuites.mockReset()
  })

  it('shows every application, and offers linking only Suites', async () => {
    const view = await mountTab([suites(), timeLinks])

    expect(view.find('[data-test="application-Suites"]').text()).toContain('Not linked')
    expect(view.find('[data-test="link-suites"]').exists()).toBe(true)
    const other = view.find('[data-test="application-TimeLinks"]').text()
    expect(other).toContain('Not in the plan')
    expect(other).toContain('Not connected yet')
    expect(view.findAll('[data-test="link-suites"]')).toHaveLength(1)
    expect(getSuitesUsage).not.toHaveBeenCalled()
  })

  it('keeps Link greyed out when the plan has no Suites', async () => {
    const view = await mountTab([suites({ inPlan: false })])

    expect(view.find('[data-test="link-suites"]').attributes('disabled')).toBeDefined()
  })

  it('shows a linked organization with its id, last sync and usage of every feature', async () => {
    getSuitesUsage.mockResolvedValue({
      canLink: false,
      problems: [],
      features: [
        { applicationFeatureId: 'u', name: 'Users', used: 8, included: 10, max: 20, isUnlimited: false, inPlan: true, fits: true },
        { applicationFeatureId: 'p', name: 'Projects', used: 12, included: 20, max: 20, isUnlimited: false, inPlan: true, fits: true },
        { applicationFeatureId: 'b', name: 'Boards', used: 31, isUnlimited: true, inPlan: true, fits: true },
      ],
    })

    const view = await mountTab([suites({ externalOrganizationId: 'suits-1', syncedAt: '2027-01-20T10:42:00Z' })])

    expect(view.find('[data-test="external-id"]').text()).toBe('suits-1')
    expect(view.find('[data-test="last-synced"]').text()).not.toBe('Never')
    const usage = view.find('[data-test="usage"]').text()
    expect(usage).toContain('8 of 10')
    expect(usage).toContain('Up to 20 with extras')
    expect(usage).toContain('12 of 20')
    expect(usage).toContain('31 of unlimited')
    expect(view.find('[data-test="link-suites"]').exists()).toBe(false)
    expect(view.find('[data-test="sync-suites"]').exists()).toBe(true)
  })

  it('says so when the last sync failed', async () => {
    getSuitesUsage.mockResolvedValue({ canLink: false, problems: [], features: [] })

    const view = await mountTab([suites({ externalOrganizationId: 'suits-1', syncedAt: '2027-01-19T10:00:00Z', syncFailedAt: '2027-01-20T10:42:00Z' })])

    expect(view.find('[data-test="sync-failed"]').exists()).toBe(true)
    expect(view.find('[data-test="last-synced"]').text()).toContain('Failed')
  })

  it('syncs again and reloads the page', async () => {
    getSuitesUsage.mockResolvedValue({ canLink: false, problems: [], features: [] })
    syncSuites.mockResolvedValue({ synced: true })
    const view = await mountTab([suites({ externalOrganizationId: 'suits-1' })])

    await view.find('[data-test="sync-suites"]').trigger('click')
    await flushPromises()

    expect(syncSuites).toHaveBeenCalledWith('org-1')
    expect(view.emitted('changed')).toHaveLength(1)
  })

  it('hides the actions without permission', async () => {
    const view = await mountTab([suites()], false)

    expect(view.find('[data-test="link-suites"]').exists()).toBe(false)
  })
})
