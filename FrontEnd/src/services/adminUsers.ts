import type { ListState } from '@/api/pagination'
import type { PaginatedResponse } from '@/api/types'
import type { LockReason } from '@/lib/lockout'
import { api } from '@/api/http'
import { toPaginationRequest } from '@/api/pagination'

/** `AuthStatus` on the server. Deleted admins are never returned. */
export type AdminUserStatus = 'None' | 'Invited' | 'Active' | 'Locked' | 'Archived'

/** An admin user as the list and detail endpoints return it (`AdminUserDto`). Never carries secrets. */
export interface AdminUser {
  id: string
  firstName: string
  lastName: string
  fullName: string
  email: string
  phoneNumber: string
  title: string
  color: string
  avatar: string
  timeZone: string
  status: AdminUserStatus
  lockReason: LockReason | null
  lockedAt: string | null
  roleId: string | null
  roleName: string | null
  isSuper: boolean
  lastLogin: string | null
}

/** The filters the admin user list accepts (`AdminUserService.GetList` on the server). */
export interface AdminUserFilters extends Record<string, unknown> {
  /** The server also accepts a list of statuses, for a multi-select filter later. */
  status: AdminUserStatus
}

/** The columns the list page can sort by, and the API column each one maps to. */
export type AdminUserSort = 'name' | 'lastLogin'
const sortColumns = { name: 'firstName', lastLogin: 'lastLogin' } as const satisfies Record<AdminUserSort, string>

export type AdminUserListState = ListState<AdminUserFilters, AdminUserSort>

/** POST /api/admin/users/list — one page of admin users. Needs `read_users`. */
export function listAdminUsers(state: AdminUserListState) {
  return api.post<PaginatedResponse<AdminUser>>('/api/admin/users/list', toPaginationRequest(state, sortColumns))
}

/** POST /api/admin/users/list filtered to one role, sorted by name. Needs `read_users`. */
export function listAdminUsersWithRole(roleId: string, pageSize: number) {
  return api.post<PaginatedResponse<AdminUser>>('/api/admin/users/list', {
    pageNumber: 1,
    pageSize,
    filters: { roleId },
    sortBy: sortColumns.name,
    sortMode: 'asc',
  })
}
