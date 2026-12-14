import type { Component } from 'vue'
import { Building, Building2, CreditCard, Globe, House, LayoutGrid, List, ReceiptText, RefreshCw, Shield, Users, Wallet } from '@lucide/vue'
import { Permissions } from '@/lib/permissions'

export interface NavItem {
  label: string
  to: string
  icon: Component
  /** Hidden unless the admin has this permission. No permission = visible to every admin. */
  permission?: string
}

export interface NavGroup {
  title?: string
  items: NavItem[]
}

/** The sidebar, in the order of the approved design. */
export const navigation: NavGroup[] = [
  { items: [{ label: 'Overview', to: '/admin', icon: House }] },
  {
    title: 'Customers',
    items: [
      { label: 'Organizations', to: '/admin/organizations', icon: Building2, permission: Permissions.OrganizationsRead },
      { label: 'Subscriptions', to: '/admin/subscriptions', icon: RefreshCw, permission: Permissions.SubscriptionsRead },
    ],
  },
  {
    title: 'Money',
    items: [
      { label: 'Invoices', to: '/admin/invoices', icon: ReceiptText, permission: Permissions.InvoicesRead },
      { label: 'Payments', to: '/admin/payments', icon: CreditCard },
    ],
  },
  {
    title: 'Catalog',
    items: [
      { label: 'Plans', to: '/admin/plans', icon: List, permission: Permissions.PlansRead },
      { label: 'Applications', to: '/admin/applications', icon: LayoutGrid, permission: Permissions.ApplicationsRead },
      { label: 'Regions', to: '/admin/regions', icon: Globe, permission: Permissions.RegionsRead },
      { label: 'Gateways', to: '/admin/gateways', icon: Wallet, permission: Permissions.GatewaysRead },
    ],
  },
  {
    title: 'Administration',
    items: [
      { label: 'Admin users', to: '/admin/users', icon: Users, permission: Permissions.UsersRead },
      { label: 'Roles and permissions', to: '/admin/roles', icon: Shield, permission: Permissions.RolesRead },
    ],
  },
  {
    title: 'Settings',
    items: [
      { label: 'Company profile', to: '/admin/settings/company-profile', icon: Building, permission: Permissions.CompanyProfileRead },
    ],
  },
]

/** Groups with only the items this admin may open; empty groups are dropped. */
export function visibleNavigation(can: (permission: string) => boolean, groups: NavGroup[] = navigation): NavGroup[] {
  return groups
    .map(group => ({ ...group, items: group.items.filter(item => !item.permission || can(item.permission)) }))
    .filter(group => group.items.length > 0)
}
