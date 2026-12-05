import type { RouteRecordRaw } from 'vue-router'
import { Permissions } from '@/lib/permissions'

const placeholder = () => import('@/views/admin/PlaceholderView.vue')

export const catalogRoutes: RouteRecordRaw[] = [
  { path: 'plans', name: 'plans', component: placeholder, meta: { title: 'Plans', section: 'Catalog', permission: Permissions.PlansRead } },
  { path: 'applications', name: 'applications', component: placeholder, meta: { title: 'Applications', section: 'Catalog' } },
  { path: 'regions', name: 'regions', component: placeholder, meta: { title: 'Regions and gateways', section: 'Catalog' } },
]
