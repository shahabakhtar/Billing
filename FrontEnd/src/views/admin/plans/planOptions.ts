import type { FilterOption } from '@/components/data/types'
import type { BillingInterval, PlanAudience, PlanSale, PlanVersionStatus } from '@/services/plans'

export const statusOptions: FilterOption<PlanVersionStatus>[] = [
  { value: 'Draft', label: 'Draft', tone: 'neutral' },
  { value: 'Published', label: 'Published', tone: 'success' },
]
export const saleOptions: FilterOption<PlanSale>[] = [
  { value: 'Active', label: 'Active' },
  { value: 'Inactive', label: 'Inactive' },
  { value: 'NotOnSale', label: 'Not on sale' },
]
export const intervalOptions: FilterOption<BillingInterval>[] = [
  { value: 'Monthly', label: 'Monthly' },
  { value: 'Yearly', label: 'Yearly' },
]
export const audienceOptions: FilterOption<PlanAudience>[] = [
  { value: 'Customers', label: 'Customers and admins' },
  { value: 'AdminsOnly', label: 'Admins only' },
]
