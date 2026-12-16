import type { RouteRecordRaw } from 'vue-router'
import { Permissions } from '@/lib/permissions'

const placeholder = () => import('@/views/admin/PlaceholderView.vue')

export const customerRoutes: RouteRecordRaw[] = [
  { path: 'organizations', name: 'organizations', component: () => import('@/views/admin/organizations/pages/OrganizationsListView.vue'), meta: { title: 'Organizations', section: 'Customers', permission: Permissions.OrganizationsRead } },
  { path: 'organizations/new', name: 'organization-create', component: () => import('@/views/admin/organizations/pages/OrganizationCreateView.vue'), meta: { title: 'Create organization', section: 'Organizations', permission: Permissions.OrganizationsCreate } },
  { path: 'organizations/:id', name: 'organization', component: () => import('@/views/admin/organizations/pages/OrganizationView.vue'), props: true, meta: { title: 'Organization', section: 'Organizations', permission: Permissions.OrganizationsRead } },
  { path: 'organizations/:id/choose-plan', name: 'organization-choose-plan', component: () => import('@/views/admin/organizations/pages/OrganizationChoosePlanView.vue'), props: true, meta: { title: 'Choose a plan', section: 'Organizations', permission: Permissions.OrganizationsCreate } },
  { path: 'subscriptions', name: 'subscriptions', component: placeholder, meta: { title: 'Subscriptions', section: 'Customers', permission: Permissions.SubscriptionsRead } },
]
