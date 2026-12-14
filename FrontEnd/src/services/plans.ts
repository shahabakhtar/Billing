import type { ListState } from '@/api/pagination'
import type { PaginatedResponse } from '@/api/types'
import type { CurrencyCode } from '@/lib/currencies'
import type { FeatureKind } from './applications'
import { toPaginationRequest } from '@/api/pagination'
import { api } from '@/api/http'

export type BillingInterval = 'Monthly' | 'Yearly'
export type PlanVersionStatus = 'Draft' | 'Published' | 'Retired'
export type SeatBillingModel = 'PerSeat' | 'SeatBundle'
/** Active and Inactive are published plans on or off sale; NotOnSale is a draft. */
export type PlanSale = 'Active' | 'Inactive' | 'NotOnSale'

/** A row of the plans list (`PlanDto`). */
export interface Plan {
  id: string
  code: string
  name: string
  interval: BillingInterval
  isActive: boolean
  isPublic: boolean
  isUnrestricted: boolean
  createdAt: string
  currentSubscriptionCount: number
  currentVersion: {
    versionNumber: number
    status: PlanVersionStatus
    trialDays: number
    applicationCount: number
    applicationNames: string[]
    activePriceCount: number
    publishScheduledAt?: string | null
  }
}

/** A feature as the plan includes it (`PlanFeatureDto`). */
export interface PlanFeature {
  applicationFeatureId: string
  code: string
  name: string
  kind: FeatureKind
  isMandatory: boolean
  isEnabled: boolean
  isUnlimited: boolean
  quantity?: number | null
  /** 0 means no extras. */
  maxAdditionalQuantity: number
  /** The pack size extras are sold in. */
  additionalQuantityStep: number
}

export interface PlanApplication {
  applicationId: string
  name: string
  features: PlanFeature[]
}

export interface PlanPriceExtra {
  applicationFeatureId: string
  applicationName: string
  featureName: string
  amount: number
}

/** One price row (`PlanPriceDto`). Switched-off and replaced rows are listed too. */
export interface PlanPrice {
  id: string
  regionId: string
  regionName: string
  gatewayId: string
  gatewayName: string
  currency: CurrencyCode
  amount: number
  isActive: boolean
  createdAt: string
  deactivatedAt?: string | null
  replacedPriceId?: string | null
  /** A newer row replaced this one, so it can't be switched on again. */
  isReplaced: boolean
  extras: PlanPriceExtra[]
}

/** One whole plan (`PlanDetailsDto`). */
export interface PlanDetails {
  id: string
  code: string
  name: string
  description: string
  interval: BillingInterval
  isActive: boolean
  isPublic: boolean
  /** Our internal plan: read-only, the server refuses every change. */
  isUnrestricted: boolean
  /** Any subscription ever: the interval and code are locked once there is one. */
  hasSubscriptions: boolean
  currentSubscriptionCount: number
  createdAt: string
  updatedAt?: string | null
  rowVersion: number
  currentVersion: {
    id: string
    versionNumber: number
    status: PlanVersionStatus
    publishedAt?: string | null
    publishScheduledAt?: string | null
    trialDays: number
    seatBillingModel: SeatBillingModel
    applications: PlanApplication[]
    prices: PlanPrice[]
  }
}

/** An application with every feature a plan can include (`PlanCatalogApplicationDto`). */
export interface CatalogApplication {
  id: string
  code: string
  name: string
  features: {
    id: string
    code: string
    name: string
    description: string
    kind: FeatureKind
    unitLabel: string
    isMandatory: boolean
    isUsers: boolean
    parentFeatureId?: string | null
  }[]
}

export interface SavePlanFeature {
  applicationFeatureId: string
  isEnabled: boolean
  isUnlimited: boolean
  quantity?: number | null
  maxAdditionalQuantity: number
  additionalQuantityStep: number
}

export interface SavePlanPrice {
  regionId: string
  gatewayId: string
  amount: number
  extras: { applicationFeatureId: string, amount: number }[]
}

/** The whole plan to create or edit. Applications or prices left out (undefined) are not touched. */
export interface SavePlanRequest {
  name: string
  code?: string | null
  description?: string | null
  interval: BillingInterval
  isPublic: boolean
  rowVersion?: number
  currentVersion?: {
    trialDays: number
    seatBillingModel: SeatBillingModel
    applications?: { applicationId: string, features: SavePlanFeature[] }[]
    prices?: SavePlanPrice[]
  }
}

export interface PublishIssue {
  /** Basics, Applications or Prices. */
  step: string
  message: string
}

/** What publishing needs (`PlanPublishCheckDto`). Warnings don't stop it. */
export interface PublishCheck {
  canPublish: boolean
  problems: PublishIssue[]
  warnings: PublishIssue[]
  publishScheduledAt?: string | null
  publishScheduledByName?: string | null
  publishFailedReason?: string | null
}

/** What switching the plan off would do (`PlanSwitchOffImpactDto`). */
export interface PlanSwitchOffImpact {
  trialsEnded: number
  subscriptionsSuspended: number
  planInvoicesVoided: number
  extrasInvoicesVoided: number
  subscriptionsNotRenewing: number
  paymentsFailed: number
}

/** What switching one price off would affect (`PlanPriceSwitchOffImpactDto`). A warning only. */
export interface PriceSwitchOffImpact {
  isLastActivePriceInDefaultRegion: boolean
  currentSubscriptionsInRegion: number
  currentSubscriptionsOnThisPrice: number
}

export type PlanAudience = 'Customers' | 'AdminsOnly'

export interface PlanFilters extends Record<string, unknown> {
  status: PlanVersionStatus[]
  sale: PlanSale[]
  interval: BillingInterval[]
  /** Who can choose the plan; both, or none, means no filter. */
  audience: PlanAudience[]
}

export type PlanSort = 'created' | 'name'
export type PlanListState = ListState<PlanFilters, PlanSort>

const sortColumns = { created: 'createdAt', name: 'name' } as const satisfies Record<PlanSort, string>
const plan = (id: string) => `/api/admin/plans/${encodeURIComponent(id)}`

/** POST /api/admin/plans/list. Opens in creation order. Search matches name and code. Needs `read_plans`. */
export function listPlans(state: PlanListState) {
  const { audience, ...filters } = state.filters
  const isPublic = audience?.length === 1 ? audience[0] === 'Customers' : undefined
  const request = toPaginationRequest({ ...state, filters }, sortColumns)
  const body = isPublic === undefined ? request : { ...request, filters: { ...request.filters, isPublic } }
  return api.post<PaginatedResponse<Plan>>('/api/admin/plans/list', body)
}

/** GET /api/admin/plans/{id}: the whole plan. Needs `read_plans`. */
export function getPlan(id: string) {
  return api.get<PlanDetails>(plan(id))
}

/** POST /api/admin/plans: creates a draft from the whole plan. Needs `create_plans`. Errors carry keys such as `Name`, `Code`, `Applications`, `Prices`. */
export function createPlan(request: SavePlanRequest) {
  return api.post<PlanDetails>('/api/admin/plans', request)
}

/** PUT /api/admin/plans/{id}. Needs `update_plans`. A stale `rowVersion` answers 400 with key `RowVersion`. */
export function updatePlan(id: string, request: SavePlanRequest) {
  return api.put<PlanDetails>(plan(id), request)
}

/** DELETE /api/admin/plans/{id}: removes a draft that was never published or subscribed to. Needs `delete_plans`. */
export function deletePlan(id: string, rowVersion?: number) {
  return api.delete(plan(id), { params: { rowVersion } })
}

export function planNameTaken(name: string, exceptId?: string) {
  return api.get<{ taken: boolean }>('/api/admin/plans/name-taken', { params: { name, exceptId } })
}

export function planCodeTaken(code: string, exceptId?: string) {
  return api.get<{ taken: boolean }>('/api/admin/plans/code-taken', { params: { code, exceptId } })
}

/** GET /api/admin/plans/catalog: the applications and features a plan can include. */
export function getPlanCatalog() {
  return api.get<CatalogApplication[]>('/api/admin/plans/catalog')
}

/** GET /api/admin/plans/{id}/publish-check. */
export function getPublishCheck(id: string) {
  return api.get<PublishCheck>(`${plan(id)}/publish-check`)
}

/** POST /api/admin/plans/{id}/publish. Needs `publish_plans`. Refused with the check's first problem when it fails. */
export function publishPlan(id: string, rowVersion?: number) {
  return api.post<PlanDetails>(`${plan(id)}/publish`, { rowVersion })
}

/** PUT /api/admin/plans/{id}/publish-schedule: publishes at `publishAt` (UTC), up to a year ahead. */
export function schedulePublish(id: string, publishAt: string, rowVersion?: number) {
  return api.put<PublishCheck>(`${plan(id)}/publish-schedule`, { publishAt, rowVersion })
}

export function cancelScheduledPublish(id: string, rowVersion?: number) {
  return api.delete<PublishCheck>(`${plan(id)}/publish-schedule`, { params: { rowVersion } })
}

export function getSwitchOffImpact(id: string) {
  return api.get<PlanSwitchOffImpact>(`${plan(id)}/switch-off-impact`)
}

/** POST /api/admin/plans/{id}/switch-off. Needs `publish_plans`. The reason is required (up to 500 characters). */
export function switchPlanOff(id: string, reason: string, rowVersion?: number) {
  return api.post<PlanSwitchOffImpact>(`${plan(id)}/switch-off`, { reason, rowVersion })
}

/** POST /api/admin/plans/{id}/switch-on. Runs the publish check first. */
export function switchPlanOn(id: string, rowVersion?: number) {
  return api.post<PlanDetails>(`${plan(id)}/switch-on`, { rowVersion })
}

export function getPriceSwitchOffImpact(id: string, priceId: string) {
  return api.get<PriceSwitchOffImpact>(`${plan(id)}/prices/${encodeURIComponent(priceId)}/switch-off-impact`)
}

export function switchPriceOff(id: string, priceId: string, rowVersion?: number) {
  return api.post(`${plan(id)}/prices/${encodeURIComponent(priceId)}/switch-off`, undefined, { params: { rowVersion } })
}

export function switchPriceOn(id: string, priceId: string, rowVersion?: number) {
  return api.post(`${plan(id)}/prices/${encodeURIComponent(priceId)}/switch-on`, undefined, { params: { rowVersion } })
}

export type SubscriptionStatus = 'Trialing' | 'Active' | 'PastDue' | 'Canceled' | 'Superseded' | 'Pending' | 'Grace' | 'Renewed' | 'Suspended'

/** An organization whose current subscription is on the plan (`PlanOrganizationDto`). */
export interface PlanOrganization {
  organizationId: string
  organizationName: string
  subscriptionId: string
  status: SubscriptionStatus
  regionName: string
  gatewayName: string
  currentPeriodStart: string
  currentPeriodEnd: string
  trialEndsAt?: string | null
  startedAt: string
}

/** POST /api/admin/plans/{id}/organizations/list: newest first; the search matches the organization's name. Needs `read_plans`. */
export function listPlanOrganizations(id: string, page: { search: string, page: number, size: number }) {
  return api.post<PaginatedResponse<PlanOrganization>>(`${plan(id)}/organizations/list`, {
    pageNumber: page.page,
    pageSize: page.size,
    searchTerm: page.search.trim() || undefined,
  })
}

/** Where a price can be set: an active region with its enabled gateways (`PlanPriceRegionDto`). */
export interface PlanPriceRegion {
  id: string
  name: string
  currency: CurrencyCode
  isDefault: boolean
  gateways: { id: string, code: string, name: string, isCash: boolean }[]
}

/** A feature of the plan that sells extras; every price needs an extra price for it (`PlanExtraFeatureDto`). */
export interface PlanExtraFeature {
  applicationFeatureId: string
  applicationName: string
  featureName: string
  additionalQuantityStep: number
  maxAdditionalQuantity: number
}

/** A plan's prices with where new ones can go (`PlanPricesDto`). */
export interface PlanPrices {
  planId: string
  status: PlanVersionStatus
  isActive: boolean
  rowVersion: number
  prices: PlanPrice[]
  regions: PlanPriceRegion[]
  extraFeatures: PlanExtraFeature[]
}

export interface PriceAmounts {
  amount: number
  extras: { applicationFeatureId: string, amount: number }[]
}

export function getPlanPrices(id: string) {
  return api.get<PlanPrices>(`${plan(id)}/prices`)
}

/** POST /api/admin/plans/{id}/prices: a price for a new region or gateway on a published plan. Needs `update_plans`. */
export function addPlanPrice(id: string, request: PriceAmounts & { regionId: string, gatewayId: string, rowVersion?: number }) {
  return api.post<PlanPrices>(`${plan(id)}/prices`, request)
}

/** PUT /api/admin/plans/{id}/prices/{priceId}: new amounts; the old row is kept, switched off. Needs `update_plans`. */
export function changePlanPrice(id: string, priceId: string, request: PriceAmounts & { rowVersion?: number }) {
  return api.put<PlanPrices>(`${plan(id)}/prices/${encodeURIComponent(priceId)}`, request)
}
