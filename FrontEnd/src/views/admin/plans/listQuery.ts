import type { FilterOption } from '@/components/data/types'
import type { ListQueryConfig } from '@/lib/listQuery'
import type { BillingInterval, PlanAudience, PlanFilters, PlanSale, PlanSort, PlanVersionStatus } from '@/services/plans'
import { manyOf } from '@/lib/listQuery'

export const pageSizes = [10, 25, 50] as const

const statuses = ['Draft', 'Published'] as const satisfies readonly PlanVersionStatus[]
const sales = ['Active', 'Inactive', 'NotOnSale'] as const satisfies readonly PlanSale[]
const intervals = ['Monthly', 'Yearly'] as const satisfies readonly BillingInterval[]
const audiences = ['Customers', 'AdminsOnly'] as const satisfies readonly PlanAudience[]

export const statusOptions: FilterOption<PlanVersionStatus>[] = [
  { value: 'Draft', label: 'Draft', tone: 'neutral' },
  { value: 'Published', label: 'Published', tone: 'success' },
]
export const saleOptions: FilterOption<PlanSale>[] = [
  { value: 'Active', label: 'Active' },
  { value: 'Inactive', label: 'Inactive' },
  { value: 'NotOnSale', label: 'Not on sale' },
]
export const intervalOptions: FilterOption<BillingInterval>[] = intervals.map(value => ({ value, label: value }))
export const audienceOptions: FilterOption<PlanAudience>[] = [
  { value: 'Customers', label: 'Customers and admins' },
  { value: 'AdminsOnly', label: 'Admins only' },
]

/** How the Plans page keeps its search, filters, sort and page in the URL. With no sort chosen, plans list in the order they were created. */
export const planListQuery: ListQueryConfig<PlanFilters, PlanSort> = {
  defaults: { search: '', filters: {}, sort: 'created', dir: 'asc', page: 1, size: 10 },
  sorts: ['created', 'name'],
  pageSizes,
  filters: {
    status: manyOf(statuses),
    sale: manyOf(sales),
    interval: manyOf(intervals),
    audience: manyOf(audiences),
  },
}
