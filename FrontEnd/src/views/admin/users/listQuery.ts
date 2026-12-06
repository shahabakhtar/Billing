import type { ListQueryConfig } from '@/lib/listQuery'
import type { AdminUserFilters, AdminUserSort, AdminUserStatus } from '@/services/adminUsers'

/** The statuses an admin can filter by (the API hides deleted admins). */
export const statusFilters = ['Active', 'Invited', 'Locked'] as const satisfies readonly AdminUserStatus[]

export const pageSizes = [10, 25, 50] as const

/** How the Admin users page keeps its list state in the URL. */
export const adminUserListQuery: ListQueryConfig<AdminUserFilters, AdminUserSort> = {
  defaults: { search: '', filters: {}, sort: 'name', dir: 'asc', page: 1, size: 10 },
  sorts: ['name', 'lastLogin'],
  // Names start A–Z; last sign-in starts with the most recent.
  firstDir: { lastLogin: 'desc' },
  pageSizes,
  filters: {
    status: value => statusFilters.find(option => option === value),
  },
}
