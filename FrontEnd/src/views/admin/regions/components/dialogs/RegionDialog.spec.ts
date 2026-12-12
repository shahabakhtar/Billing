import type { RegionDetails } from '@/services/regions'
import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import RegionDialog from './RegionDialog.vue'

const getRegion = vi.fn()
const updateRegion = vi.fn()
const createRegion = vi.fn()
vi.mock('@/services/regions', () => ({
  getRegion: (...args: unknown[]) => getRegion(...args),
  updateRegion: (...args: unknown[]) => updateRegion(...args),
  createRegion: (...args: unknown[]) => createRegion(...args),
  regionNameTaken: vi.fn().mockResolvedValue({ taken: false }),
}))

function details(overrides: Partial<RegionDetails> = {}): RegionDetails {
  return {
    id: 'r1',
    code: 'GULF',
    name: 'Gulf',
    currency: 'AED',
    isActive: true,
    isDefault: false,
    hasPrices: false,
    countries: [],
    gateways: [],
    ...overrides,
  } as RegionDetails
}

async function openEdit(region: RegionDetails) {
  getRegion.mockResolvedValue(region)
  const view = mount(RegionDialog, { props: { open: true, regionId: region.id }, attachTo: document.body })
  await flushPromises()
  return view
}

const input = () => document.querySelector<HTMLInputElement>('[data-test="region-name"]')!
const currency = () => document.querySelector<HTMLButtonElement>('[data-test="region-currency"]')!

describe('RegionDialog', () => {
  beforeEach(() => {
    getRegion.mockReset()
    updateRegion.mockReset()
    createRegion.mockReset()
    document.body.innerHTML = ''
  })

  it('opens Edit region with the name and currency filled in, and the currency can change while no plan is priced', async () => {
    await openEdit(details())

    expect(document.body.textContent).toContain('Edit region')
    expect(input().value).toBe('Gulf')
    expect(currency().textContent).toContain('AED')
    expect(currency().disabled).toBe(false)
  })

  it('locks the currency and explains why once plans are priced in the region', async () => {
    await openEdit(details({ hasPrices: true }))

    expect(currency().disabled).toBe(true)
    expect(document.body.textContent).toContain('Plans are already priced in AED in Gulf, so the currency can\'t change.')
  })

  it('saves the new name with updateRegion and keeps the region active and default flags', async () => {
    const view = await openEdit(details({ isDefault: true }))
    updateRegion.mockResolvedValue(details({ name: 'Gulf states', isDefault: true }))

    input().value = 'Gulf states'
    input().dispatchEvent(new Event('input'))
    await new Promise(resolve => setTimeout(resolve, 450))
    await flushPromises()
    document.querySelector<HTMLButtonElement>('[data-test="save-region"]')!.click()
    await flushPromises()

    expect(updateRegion).toHaveBeenCalledWith('r1', { name: 'Gulf states', currency: 'AED', isActive: true, isDefault: true })
    expect(createRegion).not.toHaveBeenCalled()
    expect(view.emitted('saved')).toHaveLength(1)
  })
})
