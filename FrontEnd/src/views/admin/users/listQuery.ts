import type { FilterOption } from '@/components/data/types'
import type { StatusTone } from '@/components/display/status'
import type { ListQueryConfig } from '@/lib/listQuery'
import type { AdminUser, AdminUserFilters, AdminUserSort, AdminUserStatus } from '@/services/adminUsers'
import { oneOf } from '@/lib/listQuery'

/** The statuses an admin can filter by (the API hides deleted admins). */
export const statusFilters = ['Active', 'Invited', 'Locked'] as const satisfies readonly AdminUserStatus[]

/** The status tone of each admin status (see components/display/status.ts). */
export const statusTone: Record<AdminUserStatus, StatusTone> = {
  Active: 'success',
  Invited: 'info',
  Locked: 'danger',
  Archived: 'neutral',
  None: 'neutral',
}

export const statusOptions: FilterOption<AdminUserStatus>[] = statusFilters.map(status => ({
  value: status,
  label: status,
  tone: statusTone[status],
}))

/** The grey line under a status, when there is more to say. */
export function statusNote(user: Pick<AdminUser, 'status' | 'lockReason'>): string {
  if (user.status !== 'Locked')
    return ''
  return user.lockReason === 'TooManyAttempts' ? 'After 5 wrong passwords' : 'Locked by an admin'
}

export const pageSizes = [10, 25, 50] as const

/** How the Admin users page keeps its list state in the URL. */
export const adminUserListQuery: ListQueryConfig<AdminUserFilters, AdminUserSort> = {
  defaults: { search: '', filters: {}, sort: 'name', dir: 'asc', page: 1, size: 10 },
  sorts: ['name', 'lastLogin'],
  // Names start A–Z; last sign-in starts with the most recent.
  firstDir: { lastLogin: 'desc' },
  pageSizes,
  filters: {
    status: oneOf(statusFilters),
  },
}
