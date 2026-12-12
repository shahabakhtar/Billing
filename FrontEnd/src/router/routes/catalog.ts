import type { RouteRecordRaw } from 'vue-router'
import { Permissions } from '@/lib/permissions'

export const catalogRoutes: RouteRecordRaw[] = [
  { path: 'plans', name: 'plans', component: () => import('@/views/admin/plans/pages/PlansListView.vue'), meta: { title: 'Plans', section: 'Catalog', permission: Permissions.PlansRead } },
  { path: 'plans/new', name: 'plan-create', component: () => import('@/views/admin/plans/pages/PlanView.vue'), meta: { title: 'New plan', section: 'Plans', permission: Permissions.PlansCreate } },
  { path: 'plans/:id', name: 'plan', component: () => import('@/views/admin/plans/pages/PlanDetailView.vue'), props: true, meta: { title: 'Plan', section: 'Plans', permission: Permissions.PlansRead } },
  { path: 'plans/:id/edit', name: 'plan-edit', component: () => import('@/views/admin/plans/pages/PlanView.vue'), props: true, meta: { title: 'Edit plan', section: 'Plans', permission: Permissions.PlansUpdate } },
  { path: 'applications', name: 'applications', component: () => import('@/views/admin/applications/pages/ApplicationsListView.vue'), meta: { title: 'Applications', section: 'Catalog', permission: Permissions.ApplicationsRead } },
  { path: 'applications/:id', name: 'application', component: () => import('@/views/admin/applications/pages/ApplicationView.vue'), props: true, meta: { title: 'Application', section: 'Applications', permission: Permissions.ApplicationsRead } },
  { path: 'regions', name: 'regions', component: () => import('@/views/admin/regions/pages/RegionsListView.vue'), meta: { title: 'Regions', section: 'Catalog', permission: Permissions.RegionsRead } },
  { path: 'gateways', name: 'gateways', component: () => import('@/views/admin/gateways/pages/GatewaysListView.vue'), meta: { title: 'Gateways', section: 'Catalog', permission: Permissions.GatewaysRead } },
]
