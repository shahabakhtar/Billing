import type { ApplicationFeature } from '@/services/applications'
import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import DisableFeatureDialog from './DisableFeatureDialog.vue'

const disableFeature = vi.fn()
vi.mock('@/services/applications', () => ({
  disableFeature: (...args: unknown[]) => disableFeature(...args),
}))

function feature(overrides: Partial<ApplicationFeature> = {}): ApplicationFeature {
  return { id: 'export', code: 'export', name: 'Export', description: '', kind: 'Boolean', unitLabel: '', isMandatory: false, isDisabled: false, ...overrides }
}

function mountDialog(value: ApplicationFeature) {
  return mount(DisableFeatureDialog, { props: { applicationId: 'suites', applicationName: 'Suites', feature: value }, attachTo: document.body })
}

const body = () => document.body
const el = <T extends Element>(selector: string) => body().querySelector<T>(selector)!

async function setValue(selector: string, value: string) {
  const input = el<HTMLInputElement | HTMLTextAreaElement>(selector)
  input.value = value
  input.dispatchEvent(new Event('input'))
  await flushPromises()
}

async function save() {
  el<HTMLButtonElement>('[data-test="disable-save"]').click()
  await flushPromises()
}

describe('DisableFeatureDialog', () => {
  beforeEach(() => {
    disableFeature.mockReset()
    document.body.innerHTML = ''
  })

  it('asks for a reason before saving', async () => {
    mountDialog(feature())
    await flushPromises()

    await save()

    expect(body().textContent).toContain('Choose a reason.')
    expect(disableFeature).not.toHaveBeenCalled()
  })

  it('requires a message when the reason is Other', async () => {
    mountDialog(feature())
    await flushPromises()
    el<HTMLInputElement>('[data-test="reason-Other"]').click()
    await flushPromises()

    await save()

    expect(body().textContent).toContain('Enter a message for customers when the reason is Other.')
    expect(disableFeature).not.toHaveBeenCalled()
  })

  it('sends the reason, message and end time', async () => {
    disableFeature.mockResolvedValue({ id: 'suites', features: [] })
    const view = mountDialog(feature())
    await flushPromises()
    el<HTMLInputElement>('[data-test="reason-Maintenance"]').click()
    await setValue('[data-test="disable-message"]', '  Back by 18:00.  ')
    el<HTMLButtonElement>('[data-test="disable-has-until"]').click()
    await flushPromises()
    await setValue('[data-test="disable-until"]', '2099-01-02T18:00')

    await save()

    expect(disableFeature).toHaveBeenCalledWith('suites', 'export', {
      reason: 'Maintenance',
      message: 'Back by 18:00.',
      until: new Date('2099-01-02T18:00').toISOString(),
    })
    expect(view.emitted('saved')).toHaveLength(1)
  })

  it('offers no end time for a deprecated feature', async () => {
    mountDialog(feature())
    await flushPromises()
    el<HTMLButtonElement>('[data-test="disable-has-until"]').click()
    await flushPromises()
    expect(body().querySelector('[data-test="disable-until"]')).not.toBeNull()

    el<HTMLInputElement>('[data-test="reason-Deprecated"]').click()
    await flushPromises()

    expect(body().querySelector('[data-test="disable-has-until"]')).toBeNull()
    expect(body().querySelector('[data-test="disable-until"]')).toBeNull()
    expect(body().querySelector('[data-test="deprecated-no-end"]')).not.toBeNull()

    disableFeature.mockResolvedValue({ id: 'suites', features: [] })
    await save()
    expect(disableFeature).toHaveBeenCalledWith('suites', 'export', { reason: 'Deprecated', message: undefined, until: undefined })
  })

  it('opens filled in when the feature is already disabled', async () => {
    mountDialog(feature({ isDisabled: true, disabledReason: 'Incident', disabledMessage: 'Broken', disabledAt: '2026-12-10T09:00:00Z' }))
    await flushPromises()

    expect(el<HTMLInputElement>('[data-test="reason-Incident"]').checked).toBe(true)
    expect(el<HTMLTextAreaElement>('[data-test="disable-message"]').value).toBe('Broken')
    expect(el<HTMLButtonElement>('[data-test="disable-save"]').textContent).toContain('Save changes')
  })

  it('shows a server error under the matching field', async () => {
    const { ApiError } = await import('@/api/errors')
    disableFeature.mockRejectedValue(Object.assign(Object.create(ApiError.prototype), { status: 400, message: 'Invalid', errors: [{ key: 'Message', message: 'The message is too long.' }] }))
    mountDialog(feature())
    await flushPromises()
    el<HTMLInputElement>('[data-test="reason-Security"]').click()
    await flushPromises()

    await save()

    expect(body().textContent).toContain('The message is too long.')
  })
})
