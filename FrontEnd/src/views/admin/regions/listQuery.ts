import type { ListQueryConfig } from '@/lib/listQuery'
import type { RegionSort } from '@/services/regions'

export const pageSizes = [10, 25, 50] as const

/** How the Regions page keeps its search, sort, and page in the URL. With no sort chosen, the server lists regions in the order they were created. */
export const regionListQuery: ListQueryConfig<Record<string, never>, RegionSort> = {
  defaults: { search: '', filters: {}, sort: 'created', dir: 'asc', page: 1, size: 10 },
  sorts: ['created', 'name', 'currency', 'status'],
  pageSizes,
  filters: {},
}
