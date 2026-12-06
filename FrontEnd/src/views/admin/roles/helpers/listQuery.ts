import type { ListQueryConfig } from '@/lib/listQuery'
import type { RoleSort } from '@/services/roles'

export const pageSizes = [10, 25, 50] as const

/** How the Roles page keeps its search and page in the URL. The server always sorts by name. */
export const roleListQuery: ListQueryConfig<Record<string, never>, RoleSort> = {
  defaults: { search: '', filters: {}, sort: 'name', dir: 'asc', page: 1, size: 10 },
  sorts: ['name'],
  pageSizes,
  filters: {},
}
