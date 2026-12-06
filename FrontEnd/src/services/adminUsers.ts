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
  /** Set only while status is Invited. */
  inviteExpiresAt: string | null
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

/** GET /api/admin/users/{id}. Needs `read_users`. */
export function getAdminUser(id: string) {
  return api.get<AdminUser>(`/api/admin/users/${id}`)
}

export interface UpdateAdminUserRequest {
  firstName: string
  lastName: string
  email: string
  phoneNumber?: string
  title?: string
  timeZone?: string
  color?: string
}

/** PUT /api/admin/users/{id}. Needs `update_users`. */
export function updateAdminUser(id: string, request: UpdateAdminUserRequest) {
  return api.put<AdminUser>(`/api/admin/users/${id}`, request)
}

/** POST /api/admin/users/{id}/lock. Needs `update_users`. */
export function lockAdminUser(id: string) {
  return api.post<AdminUser>(`/api/admin/users/${id}/lock`)
}

/** POST /api/admin/users/{id}/unlock. Needs `update_users`. */
export function unlockAdminUser(id: string) {
  return api.post<AdminUser>(`/api/admin/users/${id}/unlock`)
}

/** DELETE /api/admin/users/{id}. Needs `delete_users`. */
export function deleteAdminUser(id: string) {
  return api.delete(`/api/admin/users/${id}`)
}

/** POST /api/admin/users/{id}/invitation/resend. Needs `create_users`. */
export function resendInvitation(id: string) {
  return api.post<AdminUser>(`/api/admin/users/${id}/invitation/resend`)
}

/** DELETE /api/admin/users/{id}/invitation. Needs `create_users`. */
export function cancelInvitation(id: string) {
  return api.delete(`/api/admin/users/${id}/invitation`)
}

/** PUT /api/admin/users/{id}/role. Needs `update_users`. */
export function changeAdminRole(id: string, roleId: string) {
  return api.put<AdminUser>(`/api/admin/users/${id}/role`, { roleId })
}

export interface CreateAdminUserRequest {
  firstName: string
  lastName?: string
  email: string
  roleId: string
  title?: string
  phoneNumber?: string
  timeZone?: string
  note?: string
}

/** POST /api/admin/users. Needs `create_users`. Sends an invitation email. */
export function createAdminUser(request: CreateAdminUserRequest) {
  return api.post<AdminUser>('/api/admin/users', request)
}

/** GET /api/admin/users/email-taken. Needs `create_users` or `read_users`. */
export function emailTaken(email: string) {
  return api.get<{ taken: boolean }>('/api/admin/users/email-taken', { params: { email } })
}
