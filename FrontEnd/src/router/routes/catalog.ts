import type { RouteRecordRaw } from 'vue-router'
import { Permissions } from '@/lib/permissions'

const placeholder = () => import('@/views/admin/PlaceholderView.vue')

export const catalogRoutes: RouteRecordRaw[] = [
  { path: 'plans', name: 'plans', component: placeholder, meta: { title: 'Plans', section: 'Catalog', permission: Permissions.PlansRead } },
  { path: 'applications', name: 'applications', component: placeholder, meta: { title: 'Applications', section: 'Catalog' } },
  { path: 'regions', name: 'regions', component: () => import('@/views/admin/regions/pages/RegionsView.vue'), meta: { title: 'Regions', section: 'Catalog', permission: Permissions.RegionsRead } },
  { path: 'gateways', name: 'gateways', component: () => import('@/views/admin/gateways/pages/GatewaysView.vue'), meta: { title: 'Gateways', section: 'Catalog', permission: Permissions.GatewaysRead } },
]
