import type { SuitesOrganization, SuitesUsage } from '@/services/organizations'
import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import LinkSuitesDialog from './LinkSuitesDialog.vue'

const listSuitesOrganizations = vi.fn()
const getSuitesUsage = vi.fn()
const linkSuites = vi.fn()
vi.mock('@/services/organizations', () => ({
  listSuitesOrganizations: (...args: unknown[]) => listSuitesOrganizations(...args),
  getSuitesUsage: (...args: unknown[]) => getSuitesUsage(...args),
  linkSuites: (...args: unknown[]) => linkSuites(...args),
}))
const toast = vi.hoisted(() => ({ success: vi.fn(), warning: vi.fn(), error: vi.fn() }))
vi.mock('vue-sonner', () => ({ toast }))

const indus: SuitesOrganization = {
  id: 'suits-1', name: 'Indus Logistics', slug: 'indus-logistics', isActive: true, createdAt: '2025-11-04T00:00:00Z',
  ownerName: 'Ayesha Khan', ownerEmail: 'AYESHA@indus.pk',
}
const old: SuitesOrganization = {
  id: 'suits-2', name: 'Indus Old', slug: 'indus-old', isActive: true, createdAt: '2024-02-12T00:00:00Z',
  ownerName: 'Imran Qureshi', ownerEmail: 'imran@indus.com', linkedOrganizationId: 'org-9', linkedOrganizationName: 'Indus Freight',
}

function usage(overrides: Partial<SuitesUsage> = {}): SuitesUsage {
  return {
    status: 'Active',
    canLink: true,
    problems: [],
    features: [
      { applicationFeatureId: 'u', name: 'Users', used: 8, included: 10, max: 20, isUnlimited: false, inPlan: true, fits: true },
      { applicationFeatureId: 'b', name: 'Boards', used: 31, isUnlimited: true, inPlan: true, fits: true },
    ],
    ...overrides,
  }
}

const el = <T extends Element>(selector: string) => document.body.querySelector<T>(selector)
const text = (selector: string) => el(selector)?.textContent ?? ''

async function mountDialog() {
  const view = mount(LinkSuitesDialog, {
    props: { open: true, organizationId: 'org-1', organizationName: 'Indus Logistics', organizationSlug: 'indus-logistics', ownerName: 'Ayesha Khan', ownerEmail: 'ayesha@indus.pk' },
    attachTo: document.body,
  })
  await flushPromises()
  return view
}

async function click(selector: string) {
  el<HTMLButtonElement>(selector)!.click()
  await flushPromises()
}

async function pickAndContinue(slug: string) {
  await click(`[data-test="suites-organization-${slug}"]`)
  await click('[data-test="continue"]')
}

describe('LinkSuitesDialog', () => {
  beforeEach(() => {
    listSuitesOrganizations.mockReset().mockResolvedValue({ items: [indus, old], totalItems: 2, pageNumber: 1, pageSize: 10 })
    getSuitesUsage.mockReset()
    linkSuites.mockReset()
    toast.success.mockReset()
    toast.warning.mockReset()
    document.body.innerHTML = ''
  })

  it('lists the organizations in Company Suits, saying which are linked', async () => {
    await mountDialog()

    expect(listSuitesOrganizations).toHaveBeenCalledWith('org-1', { search: undefined, pageNumber: 1, pageSize: 10 })
    expect(text('[data-test="suites-count"]')).toBe('2 results')
    expect(text('[data-test="suites-organization-indus-logistics"]')).toContain('Not linked')
    expect(text('[data-test="suites-organization-indus-old"]')).toContain('Linked to Indus Freight')
    expect(el('[data-test="suites-organization-indus-old"] [data-test="linked-lock"]')).not.toBeNull()
    expect(el('[data-test="step-1"]')!.getAttribute('aria-current')).toBe('step')
    expect(getSuitesUsage).not.toHaveBeenCalled()
  })

  it('selects an organization, reads the usage of every feature on Continue, and links it', async () => {
    getSuitesUsage.mockResolvedValue(usage())
    linkSuites.mockResolvedValue({ synced: true })
    const view = await mountDialog()
    expect(el<HTMLButtonElement>('[data-test="continue"]')!.disabled).toBe(true)

    await click('[data-test="suites-organization-indus-logistics"]')

    expect(el('[data-test="suites-organization-indus-logistics"]')!.getAttribute('aria-checked')).toBe('true')
    expect(text('[data-test="selected"]')).toContain('Indus Logistics')
    expect(getSuitesUsage).not.toHaveBeenCalled()

    await click('[data-test="continue"]')

    expect(getSuitesUsage).toHaveBeenCalledWith('org-1', 'suits-1')
    expect(el('[data-test="step-2"]')!.getAttribute('aria-current')).toBe('step')
    expect(text('[data-test="fit-Users"]')).toContain('8 / 20')
    expect(text('[data-test="fit-Users"]')).toContain('10 in the plan, up to 10 extra')
    expect(text('[data-test="fit-Boards"]')).toContain('Unlimited')
    expect(text('[data-test="fit-summary"]')).toBe('All limits fit')
    expect(el('[data-test="owner-different"]')).toBeNull()
    expect(el('[data-test="owners-differ"]')).toBeNull()
    expect(el('[data-test="status-warning"]')).toBeNull()

    await click('[data-test="confirm-link"]')

    expect(linkSuites).toHaveBeenCalledWith('org-1', 'suits-1')
    expect(toast.success).toHaveBeenCalled()
    expect(view.emitted('linked')).toHaveLength(1)
  })

  it('goes back to the list with the organization still selected', async () => {
    getSuitesUsage.mockResolvedValue(usage())
    await mountDialog()
    await click('[data-test="suites-organization-indus-logistics"]')
    await click('[data-test="continue"]')

    await click('[data-test="back"]')

    expect(el('[data-test="suites-organization-indus-logistics"]')!.getAttribute('aria-checked')).toBe('true')
    expect(text('[data-test="selected"]')).toContain('Indus Logistics')
  })

  it('reads the usage of one already linked elsewhere too, and refuses to link it', async () => {
    getSuitesUsage.mockResolvedValue(usage({ canLink: false, problems: ['This organization in Company Suits is already linked to Indus Freight.'] }))
    await mountDialog()

    await pickAndContinue('indus-old')

    expect(getSuitesUsage).toHaveBeenCalledWith('org-1', 'suits-2')
    expect(text('[data-test="link-problems"]')).toContain('already linked to Indus Freight')
    expect(el<HTMLButtonElement>('[data-test="confirm-link"]')!.disabled).toBe(true)
  })

  it('warns when the owners differ or the subscription is unpaid, and still links', async () => {
    getSuitesUsage.mockResolvedValue(usage({ status: 'Unpaid' }))
    linkSuites.mockResolvedValue({ synced: false })
    await mountDialog()

    await pickAndContinue('indus-old')

    expect(text('[data-test="owner-different"]')).toContain('Different')
    expect(text('[data-test="owners-differ"]')).toContain('Imran Qureshi')
    expect(text('[data-test="status-warning"]')).toContain('Unpaid')
    await click('[data-test="confirm-link"]')
    expect(toast.warning).toHaveBeenCalled()
  })

  it('refuses when the usage is over what the plan allows', async () => {
    getSuitesUsage.mockResolvedValue(usage({
      canLink: false,
      problems: ['Users: 27 in use, but this plan allows at most 20.'],
      features: [{ applicationFeatureId: 'u', name: 'Users', used: 27, included: 10, max: 20, isUnlimited: false, inPlan: true, fits: false }],
    }))
    await mountDialog()

    await pickAndContinue('indus-logistics')

    expect(text('[data-test="fit-Users"]')).toContain('Over by 7')
    expect(text('[data-test="fit-summary"]')).toBe('Over the plan')
    expect(el<HTMLButtonElement>('[data-test="confirm-link"]')!.disabled).toBe(true)
  })
})
