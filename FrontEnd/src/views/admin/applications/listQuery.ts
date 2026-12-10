import type { ListQueryConfig } from '@/lib/listQuery'
import type { ApplicationSort } from '@/services/applications'

export const pageSizes = [10, 25, 50] as const

/** How the Applications page keeps its search and page in the URL. The server lists applications in their set order. */
export const applicationListQuery: ListQueryConfig<Record<string, never>, ApplicationSort> = {
  defaults: { search: '', filters: {}, sort: 'name', dir: 'asc', page: 1, size: 10 },
  sorts: ['name'],
  pageSizes,
  filters: {},
}
