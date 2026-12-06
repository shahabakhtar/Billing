import type { ListState } from '@/api/pagination'
import type { PaginatedResponse } from '@/api/types'
import { api } from '@/api/http'
import { toPaginationRequest } from '@/api/pagination'

/** A row of the roles list (`RoleDto`). `userCount` leaves out deleted admins. */
export interface Role {
  id: string
  name: string
  description: string
  isSuper: boolean
  userCount: number
  permissionCount: number
}

/** One role with the names of its permissions (`RoleDetailsDto`). */
export interface RoleDetails {
  id: string
  name: string
  description: string
  isSuper: boolean
  userCount: number
  permissions: string[]
}

/** One permission (`PermissionDto`). `parentName` is missing for a page's Read permission. */
export interface Permission {
  name: string
  shortName: string
  displayName: string
  description: string
  parentName?: string | null
}

/** The permissions of one page, Read first (`PermissionGroupDto`). */
export interface PermissionGroup {
  groupName: string
  permissions: Permission[]
}

export interface SaveRoleRequest {
  name: string
  description: string
  permissions: string[]
}

export type RoleSort = 'name'
export type RoleListState = ListState<Record<string, never>, RoleSort>

/** POST /api/admin/roles/list: one page of roles. Needs `read_roles`. The server always sorts by name. */
export function listRoles(state: RoleListState) {
  return api.post<PaginatedResponse<Role>>('/api/admin/roles/list', toPaginationRequest(state, { name: 'name' }))
}

/** GET /api/admin/roles/{id}. Needs `read_roles`. */
export function getRole(id: string) {
  return api.get<RoleDetails>(`/api/admin/roles/${encodeURIComponent(id)}`)
}

/** GET /api/admin/permissions: every permission a role can have, grouped by page. Needs `read_roles`. */
export function getPermissionGroups() {
  return api.get<PermissionGroup[]>('/api/admin/permissions')
}

/** POST /api/admin/roles. Needs `create_roles`. A taken name answers 400 with key `Name`. */
export function createRole(request: SaveRoleRequest) {
  return api.post<RoleDetails>('/api/admin/roles', request)
}

/** PUT /api/admin/roles/{id}. Needs `update_roles`; not the Owner role or your own role. */
export function updateRole(id: string, request: SaveRoleRequest) {
  return api.put<RoleDetails>(`/api/admin/roles/${encodeURIComponent(id)}`, request)
}

/** DELETE /api/admin/roles/{id}. Needs `delete_roles`; only a role no admin has. */
export function deleteRole(id: string) {
  return api.delete<unknown>(`/api/admin/roles/${encodeURIComponent(id)}`)
}

/** Minimal role info for pickers (`RoleOptionDto`). */
export interface RoleOption {
  id: string
  name: string
  description: string
  isSuper: boolean
}

/** POST /api/admin/roles/lookup — all roles, sorted by name, for a role picker. Needs `read_users` or `read_roles`. */
export function lookupRoles() {
  return api.post<RoleOption[]>('/api/admin/roles/lookup', {})
}
