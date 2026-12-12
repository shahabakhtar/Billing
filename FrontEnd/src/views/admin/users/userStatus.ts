import type { FilterOption } from '@/components/data/types'
import type { StatusTone } from '@/components/display/status'
import type { AdminUser, AdminUserStatus } from '@/services/adminUsers'

/** The statuses an admin can filter by (the API hides deleted admins). */
const statusFilters = ['Active', 'Invited', 'Locked'] as const satisfies readonly AdminUserStatus[]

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
