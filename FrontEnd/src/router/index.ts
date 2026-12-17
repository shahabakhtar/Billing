import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { decideNavigation } from './guards'
import { administrationRoutes } from './routes/administration'
import { catalogRoutes } from './routes/catalog'
import { customerRoutes } from './routes/customers'
import { moneyRoutes } from './routes/money'
import { settingsRoutes } from './routes/settings'

const routes: RouteRecordRaw[] = [
  {
    path: '/login',
    name: 'login',
    component: () => import('@/views/auth/LoginView.vue'),
    meta: { title: 'Sign in', guestOnly: true },
  },
  {
    // Reached from sign-in when the API answers 423; the reason and email travel in history state.
    path: '/locked',
    name: 'account-locked',
    component: () => import('@/views/auth/AccountLockedView.vue'),
    meta: { title: 'Account locked', guestOnly: true },
  },
  { path: '/', redirect: '/admin' },
  {
    path: '/admin',
    component: () => import('@/layouts/AppLayout.vue'),
    meta: { requiresAuth: true },
    children: [
      { path: '', name: 'overview', component: () => import('@/views/admin/OverviewView.vue'), meta: { title: 'Overview' } },
      ...customerRoutes,
      ...moneyRoutes,
      ...catalogRoutes,
      ...administrationRoutes,
      ...settingsRoutes,
    ],
  },
  {
    path: '/pay/:invoiceId',
    name: 'pay-invoice',
    component: () => import('@/views/payment/PayInvoiceView.vue'),
    meta: { title: 'Pay invoice' },
  },
  {
    path: '/payment/success',
    name: 'payment-success',
    component: () => import('@/views/payment/PaymentSuccessView.vue'),
    meta: { title: 'Payment successful' },
  },
  {
    path: '/:pathMatch(.*)*',
    name: 'not-found',
    component: () => import('@/views/not-found/NotFoundView.vue'),
    meta: { title: 'Page not found' },
  },
]

export const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes,
})

/** The admin's landing page from their role, if this app has it; otherwise Overview. */
export function homePath(): string {
  const page = useAuthStore().user?.defaultLoginPage
  if (page && page.startsWith('/')) {
    const match = router.resolve(page)
    if (match.name !== 'not-found')
      return match.fullPath
  }
  return '/admin'
}

router.beforeEach((to) => {
  const auth = useAuthStore()
  return decideNavigation(to, { isAuthenticated: auth.isAuthenticated, can: auth.can, homePath: homePath() })
})

router.afterEach((to) => {
  const title = typeof to.meta.title === 'string' ? to.meta.title : 'Billing'
  document.title = title === 'Billing' ? title : `${title} · Billing`
})
