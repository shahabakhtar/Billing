import type { ApplicationFeature } from '@/services/applications'
import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import FeatureHistoryDialog from './FeatureHistoryDialog.vue'

const getFeatureHistory = vi.fn()
vi.mock('@/services/applications', () => ({
  getFeatureHistory: (...args: unknown[]) => getFeatureHistory(...args),
}))

const feature: ApplicationFeature = { id: 'export', code: 'export', name: 'Export', description: '', kind: 'Boolean', unitLabel: '', isMandatory: false, isDisabled: false }

describe('FeatureHistoryDialog', () => {
  beforeEach(() => {
    getFeatureHistory.mockReset()
    document.body.innerHTML = ''
  })

  it('shows automatic enables as done by the system', async () => {
    getFeatureHistory.mockResolvedValue([
      { id: '2', change: 'EnabledAutomatically', changedAt: '2026-12-10T18:00:00Z' },
      { id: '1', change: 'Disabled', reason: 'Maintenance', until: '2026-12-10T18:00:00Z', changedAt: '2026-12-10T09:00:00Z', changedByName: 'Maya Torres' },
    ])

    mount(FeatureHistoryDialog, { props: { applicationId: 'suites', feature }, attachTo: document.body })
    await flushPromises()

    const items = [...document.body.querySelectorAll('[data-test="history"] li')].map(item => item.textContent ?? '')
    expect(items[0]).toContain('Enabled automatically')
    expect(items[0]).toContain('By the system, at the end time')
    expect(items[1]).toContain('Disabled: Maintenance')
    expect(items[1]).toContain('Maya Torres')
  })
})
