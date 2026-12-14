import type { RouteRecordRaw } from 'vue-router'
import { Permissions } from '@/lib/permissions'

const placeholder = () => import('@/views/admin/PlaceholderView.vue')

export const moneyRoutes: RouteRecordRaw[] = [
  { path: 'invoices', name: 'invoices', component: () => import('@/views/admin/invoices/pages/InvoicesListView.vue'), meta: { title: 'Invoices', section: 'Money', permission: Permissions.InvoicesRead } },
  { path: 'invoices/:id', name: 'invoice', component: () => import('@/views/admin/invoices/pages/InvoiceView.vue'), props: true, meta: { title: 'Invoice', section: 'Invoices', permission: Permissions.InvoicesRead } },
  { path: 'payments', name: 'payments', component: placeholder, meta: { title: 'Payments', section: 'Money' } },
]
