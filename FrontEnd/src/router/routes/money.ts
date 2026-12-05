import type { RouteRecordRaw } from 'vue-router'
import { Permissions } from '@/lib/permissions'

const placeholder = () => import('@/views/admin/PlaceholderView.vue')

export const moneyRoutes: RouteRecordRaw[] = [
  { path: 'invoices', name: 'invoices', component: placeholder, meta: { title: 'Invoices', section: 'Money', permission: Permissions.InvoicesRead } },
  { path: 'payments', name: 'payments', component: placeholder, meta: { title: 'Payments', section: 'Money' } },
]
