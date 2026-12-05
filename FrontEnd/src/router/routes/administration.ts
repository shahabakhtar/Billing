import type { RouteRecordRaw } from 'vue-router'
import { Permissions } from '@/lib/permissions'

const placeholder = () => import('@/views/admin/PlaceholderView.vue')

export const administrationRoutes: RouteRecordRaw[] = [
  { path: 'users', name: 'admin-users', component: placeholder, meta: { title: 'Admin users', section: 'Administration', permission: Permissions.UsersRead } },
  { path: 'roles', name: 'roles', component: placeholder, meta: { title: 'Roles and permissions', section: 'Administration', permission: Permissions.UsersRead } },
]
