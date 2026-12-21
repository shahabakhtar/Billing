import type { RouteRecordRaw } from 'vue-router'
import { Permissions } from '@/lib/permissions'
import { organizationTabName } from '@/views/admin/organizations/detail/organizationTabs'

const placeholder = () => import('@/views/admin/PlaceholderView.vue')
const organizationMeta = { title: 'Organization', section: 'Organizations', permission: Permissions.OrganizationsRead }

export const customerRoutes: RouteRecordRaw[] = [
  { path: 'organizations', name: 'organizations', component: () => import('@/views/admin/organizations/pages/OrganizationsListView.vue'), meta: { title: 'Organizations', section: 'Customers', permission: Permissions.OrganizationsRead } },
  { path: 'organizations/new', name: 'organization-create', component: () => import('@/views/admin/organizations/pages/OrganizationCreateView.vue'), meta: { title: 'Create organization', section: 'Organizations', permission: Permissions.OrganizationsCreate } },
  { path: 'organizations/:id/choose-plan', name: 'organization-choose-plan', component: () => import('@/views/admin/organizations/pages/OrganizationChoosePlanView.vue'), props: true, meta: { title: 'Choose a plan', section: 'Organizations', permission: Permissions.OrganizationsCreate } },
  {
    path: 'organizations/:id',
    component: () => import('@/views/admin/organizations/pages/OrganizationView.vue'),
    props: true,
    meta: organizationMeta,
    children: [
      { path: '', name: 'organization', redirect: to => ({ name: organizationTabName(to.query.tab), params: to.params }) },
      { path: 'overview', name: 'organization-overview', component: () => import('@/views/admin/organizations/detail/tabs/OrganizationOverviewTab.vue'), meta: organizationMeta },
      { path: 'subscription', name: 'organization-subscription', component: () => import('@/views/admin/organizations/detail/tabs/OrganizationSubscriptionTab.vue'), meta: organizationMeta },
      { path: 'invoices', name: 'organization-invoices', component: () => import('@/views/admin/organizations/detail/tabs/OrganizationInvoicesTabPage.vue'), meta: organizationMeta },
      { path: 'payments', name: 'organization-payments', component: () => import('@/views/admin/organizations/detail/tabs/OrganizationPaymentsTab.vue'), meta: organizationMeta },
      { path: 'users', name: 'organization-users', component: () => import('@/views/admin/organizations/detail/tabs/OrganizationUsersTab.vue'), meta: organizationMeta },
      { path: 'applications', name: 'organization-applications', component: () => import('@/views/admin/organizations/detail/tabs/OrganizationApplicationsTabPage.vue'), meta: organizationMeta },
      { path: 'more', name: 'organization-more', component: () => import('@/views/admin/organizations/detail/tabs/OrganizationMoreTab.vue'), meta: organizationMeta },
    ],
  },
  { path: 'subscriptions', name: 'subscriptions', component: placeholder, meta: { title: 'Subscriptions', section: 'Customers', permission: Permissions.SubscriptionsRead } },
]
