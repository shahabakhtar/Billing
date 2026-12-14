import type { RouteRecordRaw } from 'vue-router'
import { Permissions } from '@/lib/permissions'

export const settingsRoutes: RouteRecordRaw[] = [
  { path: 'settings/company-profile', name: 'company-profile', component: () => import('@/views/admin/settings/pages/CompanyProfileView.vue'), meta: { title: 'Company profile', section: 'Settings', permission: Permissions.CompanyProfileRead } },
]
