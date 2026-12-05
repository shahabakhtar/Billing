import type { RouteRecordRaw } from 'vue-router'
import { Permissions } from '@/lib/permissions'

const placeholder = () => import('@/views/admin/PlaceholderView.vue')

export const customerRoutes: RouteRecordRaw[] = [
  { path: 'organizations', name: 'organizations', component: placeholder, meta: { title: 'Organizations', section: 'Customers' } },
  { path: 'subscriptions', name: 'subscriptions', component: placeholder, meta: { title: 'Subscriptions', section: 'Customers', permission: Permissions.SubscriptionsRead } },
]
