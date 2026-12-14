import type { ListState } from '@/api/pagination'
import type { PaginatedResponse } from '@/api/types'
import { toPaginationRequest } from '@/api/pagination'
import { api } from '@/api/http'
import type { CurrencyCode } from '@/lib/currencies'
import type { Gateway } from './gateways'

/** An ISO currency code; the list is in `@/lib/currencies`. */
export type Currency = CurrencyCode

export interface Country {
  code: string
  name: string
}

/** A gateway as a regions list row shows it (`RegionGatewaySummaryDto`), in checkout order. */
export interface RegionGatewaySummary {
  gatewayId: string
  code: string
  name: string
  isCash: boolean
  isEnabled: boolean
  /** False when the gateway is switched off in code. */
  gatewayIsActive: boolean
}

/** A row of the regions list (`RegionDto`), with its countries by name and its gateways in checkout order. */
export interface Region {
  id: string
  code: string
  name: string
  currency: Currency
  isActive: boolean
  isDefault: boolean
  countries: Country[]
  gateways: RegionGatewaySummary[]
  hasOnlineGateway: boolean
  hasActiveOnlineGateway: boolean
}

/** A gateway attached to a region (`RegionGatewayDto`). `priceCount` > 0 means it can be disabled but not removed. */
export interface RegionGateway {
  gatewayId: string
  code: string
  name: string
  isCash: boolean
  gatewayIsActive: boolean
  isEnabled: boolean
  sortOrder: number
  priceCount: number
}

/** One region (`RegionDetailsDto`). Every change to a region's countries or gateways answers with this. */
export interface RegionDetails {
  id: string
  code: string
  name: string
  currency: Currency
  isActive: boolean
  isDefault: boolean
  /** Once a plan is priced in the region its currency can't change. */
  hasPrices: boolean
  countries: Country[]
  gateways: RegionGateway[]
}

/** A country for the countries window, with the region it is in now (`CountryOptionDto`). */
export interface CountryOption extends Country {
  regionId?: string | null
  regionName?: string | null
}

/** What disabling a gateway in a region would affect (`GatewayImpactDto`). A warning only; disabling is never blocked. */
export interface GatewayImpact {
  gatewayId: string
  gatewayName: string
  paymentsInProgress: number
  unpaidInvoices: number
  renewalsDueSoon: number
  renewalsWindowDays: number
  isLastOnlineGateway: boolean
  priceCount: number
}

export interface SaveRegionRequest {
  name: string
  currency: Currency
  isActive: boolean
  isDefault: boolean
}

export type RegionSort = 'created' | 'name' | 'currency' | 'status'
export type RegionListState = ListState<Record<string, never>, RegionSort>

const sortColumns = {
  created: 'createdAt',
  name: 'name',
  currency: 'currency',
  status: 'status',
} as const satisfies Record<RegionSort, string>

const region = (id: string) => `/api/admin/regions/${encodeURIComponent(id)}`

/** POST /api/admin/regions/list. Opens in creation order. Search also matches country names and codes. Needs `read_regions`. */
export function listRegions(state: RegionListState) {
  return api.post<PaginatedResponse<Region>>('/api/admin/regions/list', toPaginationRequest(state, sortColumns))
}

/** GET /api/admin/regions/{id}. Needs `read_regions`. */
export function getRegion(id: string) {
  return api.get<RegionDetails>(region(id))
}

/** POST /api/admin/regions. Needs `create_regions`. The code is made from the name; Cash is attached. A taken name answers 400 with key `Name`. */
export function createRegion(request: SaveRegionRequest) {
  return api.post<RegionDetails>('/api/admin/regions', request)
}

/** PUT /api/admin/regions/{id}: name, currency, active and default. Needs `update_regions`. The currency is refused (key `Currency`) once plans are priced in the region; a taken name answers 400 with key `Name`. */
export function updateRegion(id: string, request: SaveRegionRequest) {
  return api.put<RegionDetails>(region(id), request)
}

/** GET /api/admin/regions/name-taken: whether another region has this name, ignoring case. Pass the region being edited as `exceptId`. */
export function regionNameTaken(name: string, exceptId?: string) {
  return api.get<{ taken: boolean }>('/api/admin/regions/name-taken', { params: { name, exceptId } })
}

/** PUT /api/admin/regions/{id}/default: makes the region the only default. An inactive region is refused. Needs `update_regions`. */
export function setDefaultRegion(id: string) {
  return api.put<RegionDetails>(`${region(id)}/default`)
}

/** A region as pickers list it (`RegionOptionDto`). */
export interface RegionOption {
  id: string
  code: string
  name: string
  currency: Currency
  isActive: boolean
  isDefault: boolean
}

/** POST /api/admin/regions/lookup: every region, for filters and pickers. Needs `read_regions`, a plan permission or `read_organizations`. */
export function lookupRegions() {
  return api.post<PaginatedResponse<RegionOption>>('/api/admin/regions/lookup', { pageNumber: 1, pageSize: 100 })
}

/** POST /api/admin/countries/lookup: every country with the region it is in, for in-browser search (at most 300). Needs `read_regions` or `create_organizations`. */
export function lookupAllCountries() {
  return api.post<PaginatedResponse<CountryOption>>('/api/admin/countries/lookup', { pageNumber: 1, pageSize: 300 })
}

/** POST /api/admin/regions/{id}/countries: adds a country that is in no region. Needs `update_regions`. */
export function addRegionCountry(id: string, countryCode: string) {
  return api.post<RegionDetails>(`${region(id)}/countries`, { countryCode })
}

/** PUT /api/admin/regions/{id}/countries/{code}: moves a country here from another region in one step. Needs `update_regions`. */
export function moveRegionCountry(id: string, countryCode: string) {
  return api.put<RegionDetails>(`${region(id)}/countries/${encodeURIComponent(countryCode)}`)
}

/** DELETE /api/admin/regions/{id}/countries/{code}: the country then uses the default region. Needs `update_regions`. */
export function removeRegionCountry(id: string, countryCode: string) {
  return api.delete<RegionDetails>(`${region(id)}/countries/${encodeURIComponent(countryCode)}`)
}

/** GET /api/admin/gateways: every gateway at once, for the region's gateway window. */
export function listAllGateways() {
  return api.get<Gateway[]>('/api/admin/gateways')
}

/** POST /api/admin/regions/{id}/gateways: attaches a gateway at the end of the checkout order. Needs `update_regions`. */
export function attachRegionGateway(id: string, gatewayId: string, isEnabled = true) {
  return api.post<RegionDetails>(`${region(id)}/gateways`, { gatewayId, isEnabled })
}

/** DELETE /api/admin/regions/{id}/gateways/{gatewayId}. Refused for Cash and for a gateway plan prices use. Needs `update_regions`. */
export function detachRegionGateway(id: string, gatewayId: string) {
  return api.delete<RegionDetails>(`${region(id)}/gateways/${encodeURIComponent(gatewayId)}`)
}

/** PUT /api/admin/regions/{id}/gateways/{gatewayId}: enables or disables it. Cash stays enabled. Needs `update_regions`. */
export function setRegionGatewayEnabled(id: string, gatewayId: string, isEnabled: boolean) {
  return api.put<RegionDetails>(`${region(id)}/gateways/${encodeURIComponent(gatewayId)}`, { isEnabled })
}

/** PUT /api/admin/regions/{id}/gateways/order: every attached gateway once, in checkout order. Needs `update_regions`. */
export function reorderRegionGateways(id: string, gatewayIds: string[]) {
  return api.put<RegionDetails>(`${region(id)}/gateways/order`, { gatewayIds })
}

/** GET /api/admin/regions/{id}/gateways/{gatewayId}/impact: what disabling would affect, for the warning. Needs `update_regions`. */
export function getGatewayImpact(id: string, gatewayId: string) {
  return api.get<GatewayImpact>(`${region(id)}/gateways/${encodeURIComponent(gatewayId)}/impact`)
}
