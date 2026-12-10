import type { ListQueryConfig } from '@/lib/listQuery'
import type { GatewaySort } from '@/services/gateways'

export const pageSizes = [10, 25, 50] as const

/** How the Gateways page keeps its search and page in the URL. The server lists Cash first, then by name. */
export const gatewayListQuery: ListQueryConfig<Record<string, never>, GatewaySort> = {
  defaults: { search: '', filters: {}, sort: 'name', dir: 'asc', page: 1, size: 10 },
  sorts: ['name'],
  pageSizes,
  filters: {},
}
