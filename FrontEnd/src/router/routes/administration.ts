import type { RouteRecordRaw } from 'vue-router'
import { Permissions } from '@/lib/permissions'

const roleEdit = () => import('@/views/admin/roles/pages/RoleEditView.vue')

export const administrationRoutes: RouteRecordRaw[] = [
  { path: 'users', name: 'admin-users', component: () => import('@/views/admin/users/pages/AdminUsersListView.vue'), meta: { title: 'Admin users', section: 'Administration', permission: Permissions.UsersRead } },
  { path: 'users/new', name: 'admin-user-create', component: () => import('@/views/admin/users/pages/AdminUserCreateView.vue'), meta: { title: 'Create admin', section: 'Administration', permission: Permissions.UsersCreate } },
  { path: 'users/:id', name: 'admin-user', component: () => import('@/views/admin/users/pages/AdminUserView.vue'), props: true, meta: { title: 'Admin user', section: 'Administration', permission: Permissions.UsersRead } },
  { path: 'roles', name: 'roles', component: () => import('@/views/admin/roles/pages/RolesListView.vue'), meta: { title: 'Roles and permissions', section: 'Administration', permission: Permissions.RolesRead } },
  { path: 'roles/new', name: 'role-create', component: roleEdit, meta: { title: 'Create role', section: 'Roles and permissions', permission: Permissions.RolesCreate } },
  { path: 'roles/:id', name: 'role', component: roleEdit, props: true, meta: { title: 'Role', section: 'Roles and permissions', permission: Permissions.RolesRead } },
]
