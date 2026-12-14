import type { CompanyProfile } from '@/services/companyProfile'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { ApiError } from '@/api/errors'
import { useAuthStore } from '@/stores/auth'
import CompanyProfileView from './CompanyProfileView.vue'

const empty: CompanyProfile = { isFilledIn: false, name: '', legalName: '', registrationNumber: '', email: '', phoneNumber: '', website: '', rowVersion: null }
const saved: CompanyProfile = { ...empty, isFilledIn: true, name: 'Teamstack', email: 'billing@example.com', rowVersion: 7, updatedAt: '2026-12-13T10:00:00Z' }

const getCompanyProfile = vi.fn()
const saveCompanyProfile = vi.fn()
vi.mock('@/services/companyProfile', () => ({
  getCompanyProfile: (...args: unknown[]) => getCompanyProfile(...args),
  saveCompanyProfile: (...args: unknown[]) => saveCompanyProfile(...args),
}))
vi.mock('@/services/regions', () => ({
  lookupAllCountries: vi.fn().mockResolvedValue({ items: [{ code: 'PK', name: 'Pakistan' }], totalItems: 1 }),
}))
vi.mock('vue-sonner', () => ({ toast: { success: vi.fn(), error: vi.fn() } }))

async function mountView(permissions: string[]) {
  useAuthStore().user = {
    id: 'me', firstName: 'Maya', lastName: 'Torres', fullName: 'Maya Torres', email: 'maya@example.com', roleId: 'owner', defaultLoginPage: '/admin',
    permissions,
  }
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/admin/settings/company-profile', component: CompanyProfileView }] })
  await router.push('/admin/settings/company-profile')
  await router.isReady()
  const view = mount(CompanyProfileView, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return view
}

describe('CompanyProfileView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    getCompanyProfile.mockReset()
    saveCompanyProfile.mockReset()
    document.body.innerHTML = ''
  })

  it('says invoices show no seller until it is filled in, and asks for the name and email', async () => {
    getCompanyProfile.mockResolvedValue(empty)
    const view = await mountView(['read_company_profile', 'update_company_profile'])

    expect(view.find('[data-test="not-filled-in"]').exists()).toBe(true)
    await view.find('[data-test="company-city"]').setValue('Lahore')
    await view.find('[data-test="save-company"]').trigger('click')
    await flushPromises()

    expect(saveCompanyProfile).not.toHaveBeenCalled()
    expect(view.text()).toContain('Enter the company name.')
    expect(view.text()).toContain('Enter the billing email.')
    expect(view.text()).toContain('Enter the street address, or clear the address.')
  })

  it('saves with the row version it loaded', async () => {
    getCompanyProfile.mockResolvedValue(saved)
    saveCompanyProfile.mockResolvedValue({ ...saved, name: 'Teamstack Ltd', rowVersion: 8 })
    const view = await mountView(['read_company_profile', 'update_company_profile'])

    await view.find('[data-test="company-name"]').setValue('Teamstack Ltd')
    await view.find('[data-test="save-company"]').trigger('click')
    await flushPromises()

    expect(saveCompanyProfile).toHaveBeenCalledWith(expect.objectContaining({ name: 'Teamstack Ltd', email: 'billing@example.com', address: null, rowVersion: 7 }))
  })

  it('asks to reload when someone else saved first', async () => {
    getCompanyProfile.mockResolvedValue(saved)
    saveCompanyProfile.mockRejectedValue(new ApiError(400, 'Bad request', 'Request failed', [{ key: 'RowVersion', message: 'Someone else changed the company profile.' }]))
    const view = await mountView(['read_company_profile', 'update_company_profile'])

    await view.find('[data-test="company-name"]').setValue('Teamstack Ltd')
    await view.find('[data-test="save-company"]').trigger('click')
    await flushPromises()

    expect(view.text()).toContain('Reload the page to see their changes.')
  })

  it('is read-only without the update permission', async () => {
    getCompanyProfile.mockResolvedValue(saved)
    const view = await mountView(['read_company_profile'])

    expect(view.find('[data-test="save-company"]').exists()).toBe(false)
    expect(view.find('[data-test="company-name"]').element.closest('fieldset')!.disabled).toBe(true)
  })
})
