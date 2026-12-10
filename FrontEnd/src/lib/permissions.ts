/** Permission names, mirroring `Permissions` in Backend/Core/Domain/Entities/User/Permission.cs. */
export const Permissions = {
  PlansRead: 'read_plans',
  PlansCreate: 'create_plans',
  PlansUpdate: 'update_plans',
  RegionsRead: 'read_regions',
  RegionsCreate: 'create_regions',
  RegionsUpdate: 'update_regions',
  GatewaysRead: 'read_gateways',
  SubscriptionsRead: 'read_subscriptions',
  SubscriptionsCreate: 'create_subscriptions',
  SubscriptionsUpdate: 'update_subscriptions',
  InvoicesRead: 'read_invoices',
  InvoicesCreate: 'create_invoices',
  PaymentsRecord: 'record_payments',
  InvoicesExtendDueDate: 'extend_invoice_due_date',
  EntitlementsRead: 'read_entitlements',
  UsersRead: 'read_users',
  UsersCreate: 'create_users',
  UsersUpdate: 'update_users',
  UsersDelete: 'delete_users',
  RolesRead: 'read_roles',
  RolesCreate: 'create_roles',
  RolesUpdate: 'update_roles',
  RolesDelete: 'delete_roles',
} as const

export type PermissionName = (typeof Permissions)[keyof typeof Permissions]
