import type { ListState } from '@/api/pagination'
import type { PaginatedResponse } from '@/api/types'
import { api } from '@/api/http'

/** A payment gateway (`GatewayDto`). Gateways are set up in code and are read-only in the portal. */
export interface Gateway {
  id: string
  code: string
  name: string
  isCash: boolean
  isMerchantOfRecord: boolean
  supportsSubscriptions: boolean
  supportsSeats: boolean
  isActive: boolean
}

/** A region a gateway is attached to (`GatewayRegionDto`). */
export interface GatewayRegion {
  regionId: string
  name: string
  isEnabled: boolean
}

/** One gateway with the regions that offer it (`GatewayDetailsDto`). */
export interface GatewayDetails extends Gateway {
  regions: GatewayRegion[]
}

export type GatewaySort = 'name'
export type GatewayListState = ListState<Record<string, never>, GatewaySort>

/** POST /api/admin/gateways/list: one page of gateways, Cash first, then by name. Search matches name or code. Needs `read_gateways`. */
export function listGateways(state: GatewayListState) {
  return api.post<PaginatedResponse<Gateway>>('/api/admin/gateways/list', { pageNumber: state.page, pageSize: state.size, searchTerm: state.search.trim() || undefined })
}

/** GET /api/admin/gateways/{id}: the gateway with its regions, for the view-only window. Needs `read_gateways`. */
export function getGateway(id: string) {
  return api.get<GatewayDetails>(`/api/admin/gateways/${encodeURIComponent(id)}`)
}
