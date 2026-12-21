export const organizationTabs = [
  { key: 'overview', label: 'Overview', name: 'organization-overview', path: 'overview' },
  { key: 'subscription', label: 'Subscription', name: 'organization-subscription', path: 'subscription' },
  { key: 'invoices', label: 'Invoices', name: 'organization-invoices', path: 'invoices' },
  { key: 'payments', label: 'Payments', name: 'organization-payments', path: 'payments' },
  { key: 'users', label: 'Users', name: 'organization-users', path: 'users' },
  { key: 'applications', label: 'Applications', name: 'organization-applications', path: 'applications' },
  { key: 'more', label: 'More', name: 'organization-more', path: 'more' },
] as const

export type OrganizationTabKey = typeof organizationTabs[number]['key']

export function organizationTabName(tab: unknown) {
  return organizationTabs.find(item => item.key === tab)?.name ?? 'organization-overview'
}
