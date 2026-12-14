import { api } from '@/api/http'

export interface CompanyAddress {
  line1: string
  line2?: string | null
  city: string
  state?: string | null
  postalCode?: string | null
  countryCode?: string | null
  countryName?: string | null
}

/** Our company as the seller on invoices (`CompanyProfileDto`). */
export interface CompanyProfile {
  /** False until the profile has been saved once. */
  isFilledIn: boolean
  name: string
  legalName: string
  registrationNumber: string
  email: string
  phoneNumber: string
  website: string
  address?: CompanyAddress | null
  updatedAt?: string | null
  updatedByName?: string | null
  rowVersion?: number | null
}

export interface SaveCompanyProfileRequest {
  name: string
  legalName?: string
  registrationNumber?: string
  email: string
  phoneNumber?: string
  website?: string
  address?: { line1?: string, line2?: string, city?: string, state?: string, postalCode?: string } | null
  countryCode?: string
  rowVersion?: number | null
}

/** GET /api/admin/company-profile. Needs `read_company_profile`. */
export function getCompanyProfile() {
  return api.get<CompanyProfile>('/api/admin/company-profile')
}

/** PUT /api/admin/company-profile: applies to invoices issued from now on. Needs `update_company_profile`. */
export function saveCompanyProfile(request: SaveCompanyProfileRequest) {
  return api.put<CompanyProfile>('/api/admin/company-profile', request)
}
