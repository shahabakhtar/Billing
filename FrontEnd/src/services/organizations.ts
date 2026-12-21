import type { ListState } from '@/api/pagination'
import type { PaginatedResponse } from '@/api/types'
import type { CurrencyCode } from '@/lib/currencies'
import type { FeatureKind } from './applications'
import type { BillingInterval, SeatBillingModel } from './plans'
import { api } from '@/api/http'
import { toPaginationRequest } from '@/api/pagination'

export type SubscriptionStatus = 'Trialing' | 'Pending' | 'Active' | 'Grace' | 'Unpaid' | 'Cancelled'
export type SubscriptionCancellationReason = 'NotPaid' | 'PlanChanged' | 'StoppedByAdmin' | 'PlanDoesNotFit' | 'PlanUnavailable'
export type InvoiceStatus = 'Open' | 'Overdue' | 'PartiallyPaid' | 'Paid' | 'Expired' | 'Cancelled'
export type InvoiceKind = 'First' | 'Renewal' | 'Extras' | 'PlanChange' | 'Manual'
export type InvoiceLineType = 'Plan' | 'ExtraUnits' | 'Manual' | 'Credit'
export type CompanySize = 'From1To10' | 'From11To50' | 'From51To200' | 'From201To500' | 'From501To1000' | 'Over1000'
export type Industry = 'SoftwareAndIt' | 'MarketingAndAdvertising' | 'EcommerceAndRetail' | 'FinanceAndInsurance' | 'Healthcare'
  | 'Education' | 'ConsultingAndServices' | 'MediaAndEntertainment' | 'NonProfit' | 'Other'
export type ReferralSource = 'GoogleSearch' | 'SocialMedia' | 'LinkedIn' | 'YouTube' | 'FriendOrColleague' | 'BlogOrArticle' | 'Event' | 'Other'
export type OwnerEmailStatus = 'Free' | 'OrganizationUser' | 'Admin'

/** The current subscription as the list shows it (`OrganizationSubscriptionSummaryDto`). */
export interface OrganizationSubscriptionSummary {
  id: string
  status: SubscriptionStatus
  planId: string
  planName: string
  isUnrestricted: boolean
  regionName: string
  trialEndsAt?: string | null
  currentPeriodStart: string
  currentPeriodLastDay: string
  /** The oldest unpaid invoice's due date, or the renewal date when nothing is owed. */
  nextDate?: string | null
}

/** A row of the organizations list (`OrganizationListItemDto`). */
export interface OrganizationListItem {
  id: string
  name: string
  slug: string
  isActive: boolean
  createdAt: string
  countryCode: string
  countryName: string
  ownerName?: string | null
  ownerEmail?: string | null
  subscription?: OrganizationSubscriptionSummary | null
}

export interface OrganizationUser {
  id: string
  firstName: string
  lastName: string
  email: string
  isOwner: boolean
  addedAt: string
}

export interface OrganizationSubscriptionFeature {
  applicationFeatureId: string
  name: string
  kind: FeatureKind
  unitLabel: string
  isEnabled: boolean
  isUnlimited: boolean
  quantity?: number | null
  /** Extras on unpaid invoices: not usable yet. */
  pendingExtra: number
  activeExtra: number
  maxAdditionalQuantity: number
  additionalQuantityStep: number
  pendingInvoiceNumber?: string | null
}

export interface OrganizationSubscription {
  id: string
  status: SubscriptionStatus
  cancellationReason?: SubscriptionCancellationReason | null
  planId: string
  planName: string
  isUnrestricted: boolean
  versionNumber: number
  interval: BillingInterval
  regionName: string
  gatewayName: string
  currency: CurrencyCode
  amount: number
  startedAt: string
  currentPeriodStart: string
  currentPeriodLastDay: string
  trialEndsAt?: string | null
  applications: { applicationId: string, name: string, features: OrganizationSubscriptionFeature[] }[]
}

/** The organization page (`OrganizationDetailsDto`). */
export interface OrganizationDetails {
  id: string
  name: string
  slug: string
  isActive: boolean
  createdAt: string
  trialUsedAt?: string | null
  legalName: string
  registrationNumber: string
  email: string
  phoneNumber: string
  website: string
  countryCode: string
  countryName: string
  address?: string | null
  companySize?: CompanySize | null
  industry?: Industry | null
  referralSource?: ReferralSource | null
  currency?: CurrencyCode | null
  timeZone: string
  dateFormat: string
  users: OrganizationUser[]
  subscription?: OrganizationSubscription | null
  nextInvoice?: { id: string, number: string, kind: InvoiceKind, currency: CurrencyCode, total: number, dueOn: string } | null
  invoiceCount: number
  applications: OrganizationApplication[]
}

export interface OrganizationApplication {
  applicationId: string
  name: string
  inPlan: boolean
  /** Only Company Suits can be linked for now. */
  canLink: boolean
  /** The organization's id in the application; empty until it is linked. */
  externalOrganizationId?: string | null
  linkedAt?: string | null
  syncedAt?: string | null
  syncFailedAt?: string | null
}

export interface OrganizationInvoice {
  id: string
  number: string
  kind: InvoiceKind
  status: InvoiceStatus
  currency: CurrencyCode
  total: number
  planName: string
  periodStart: string
  periodLastDay: string
  issuedAt: string
  dueOn: string
  payableUntil: string
  interval: BillingInterval
  /** How it is paid: `cash` or `polar`. */
  gatewayCode: string
  gatewayName: string
}

/** An invoice exactly as it was issued (`OrganizationInvoiceDetailsDto`). */
export interface OrganizationInvoiceDetails extends Omit<OrganizationInvoice, 'gatewayCode'> {
  amountDue: number
  gatewayName: string
  paidAt?: string | null
  trialEndsAt?: string | null
  sellerName: string
  sellerAddress: string
  sellerEmail: string
  payerName: string
  payerAddress: string
  payerEmail: string
  statusLabel: string
  kindLabel: string
  regionCode: string
  applications: string[]
  startedAt?: string | null
  payWith: string
  howToPay: string
  lines: {
    lineType: InvoiceLineType
    description: string
    quantity: number
    unitAmount: number
    lineTotal: number
    periodStart?: string | null
    periodLastDay?: string | null
    periodText?: string | null
  }[]
}

export type LedgerEntryType = 'Invoice' | 'Payment' | 'Closed'

export interface LedgerEntry {
  type: LedgerEntryType
  date: string
  what: string
  detail: string
  invoiceId: string
  invoiceNumber: string
  invoiced?: number | null
  paid?: number | null
  balanceOwed: number
}

export interface OrganizationLedger extends PaginatedResponse<LedgerEntry> {
  currency?: CurrencyCode | null
  totalInvoiced: number
  totalPaid: number
  balanceOwed: number
}

export interface OrganizationInvoiceQuery {
  page: number
  size: number
  search: string
  status: InvoiceStatus[]
  kind: InvoiceKind[]
  gateway: string[]
  issued: { from: string, to: string } | null
  due: { from: string, to: string } | null
  amountMin: string
  amountMax: string
}

export interface OrganizationLedgerQuery {
  page: number
  size: number
  search: string
  type: 'invoice' | 'payment' | null
  period: { from: string, to: string } | null
}

export interface OwnerEmailCheck {
  status: OwnerEmailStatus
  firstName?: string | null
  lastName?: string | null
  ownedOrganizations: number
}

/** A feature of a plan on offer (`OrganizationPlanFeatureDto`). Only switched-on features are listed. */
export interface PlanOptionFeature {
  applicationFeatureId: string
  code: string
  name: string
  kind: FeatureKind
  unitLabel: string
  isUnlimited: boolean
  quantity?: number | null
  maxAdditionalQuantity: number
  additionalQuantityStep: number
  /** The price of one pack of `additionalQuantityStep` units; set only when the feature sells extras. */
  extraPackAmount?: number | null
}

/** A plan the organization can be given (`OrganizationPlanOptionDto`), with its Cash price in the region. */
export interface PlanOption {
  id: string
  name: string
  description: string
  interval: BillingInterval
  isPublic: boolean
  isUnrestricted: boolean
  trialDays: number
  seatBillingModel: SeatBillingModel
  priceId: string
  currency: CurrencyCode
  amount: number
  gatewayName: string
  isCash: boolean
  applications: { applicationId: string, name: string, features: PlanOptionFeature[] }[]
}

/** One page of the plans on offer, with the region they are priced for. */
export interface PlanOptionsPage extends PaginatedResponse<PlanOption> {
  region: { id: string, code: string, name: string, currency: CurrencyCode, isActive: boolean, isDefault: boolean }
}

export interface PlanOptionsQuery {
  page: number
  size: number
  search: string
  interval?: BillingInterval | null
  seatBillingModel?: SeatBillingModel | null
  hasTrial?: boolean | null
}

export interface CreateOrganizationRequest {
  name: string
  legalName?: string
  registrationNumber?: string
  email?: string
  phoneNumber?: string
  website?: string
  countryCode: string
  companySize?: CompanySize | null
  industry?: Industry | null
  referralSource?: ReferralSource | null
  address?: { line1?: string, line2?: string, city?: string, state?: string, postalCode?: string } | null
  owner: { firstName: string, lastName: string, email: string }
  planId: string
  extras: { applicationFeatureId: string, quantity: number }[]
}

export interface CreatedOrganization {
  id: string
  slug: string
  ownerUserId: string
  subscriptionId: string
  subscriptionStatus: SubscriptionStatus
  invoiceId: string
  invoiceNumber: string
  invoiceStatus: InvoiceStatus
  currency: CurrencyCode
  invoiceTotal: number
  dueOn: string
}

export interface OrganizationFilters extends Record<string, unknown> {
  status: SubscriptionStatus[]
  planId: string[]
  regionId: string[]
}

export type OrganizationSort = 'created' | 'name'
export type OrganizationListState = ListState<OrganizationFilters, OrganizationSort>

const sortColumns = { created: 'createdAt', name: 'name' } as const satisfies Record<OrganizationSort, string>
const organization = (id: string) => `/api/admin/organizations/${encodeURIComponent(id)}`

/** POST /api/admin/organizations/list. Newest first. Search matches name, slug and owner email. Needs `read_organizations`. */
export function listOrganizations(state: OrganizationListState) {
  return api.post<PaginatedResponse<OrganizationListItem>>('/api/admin/organizations/list', toPaginationRequest(state, sortColumns))
}

/** GET /api/admin/organizations/{id}: details, owner, the current subscription's copy of its plan. Needs `read_organizations`. */
export function getOrganization(id: string) {
  return api.get<OrganizationDetails>(organization(id))
}

/** POST /api/admin/organizations/{id}/invoices/list: a page of invoices, newest first. Search matches the number. Needs `read_organizations`. */
export function listOrganizationInvoices(id: string, query: OrganizationInvoiceQuery) {
  const filters: Record<string, unknown> = {}
  if (query.status.length) filters.status = query.status
  if (query.kind.length) filters.kind = query.kind
  if (query.gateway.length) filters.gateway = query.gateway
  if (query.issued) Object.assign(filters, { issuedFrom: query.issued.from, issuedTo: query.issued.to })
  if (query.due) Object.assign(filters, { dueFrom: query.due.from, dueTo: query.due.to })
  if (query.amountMin.trim()) filters.amountMin = query.amountMin.trim()
  if (query.amountMax.trim()) filters.amountMax = query.amountMax.trim()
  return api.post<PaginatedResponse<OrganizationInvoice>>(`${organization(id)}/invoices/list`, {
    pageNumber: query.page,
    pageSize: query.size,
    searchTerm: query.search.trim() || undefined,
    filters,
  })
}

/** POST /api/admin/organizations/{id}/ledger/list: invoices and payments in date order with what is owed. Needs `read_organizations`. */
export function listOrganizationLedger(id: string, query: OrganizationLedgerQuery) {
  const filters: Record<string, unknown> = {}
  if (query.type) filters.type = query.type
  if (query.period) Object.assign(filters, { from: query.period.from, to: query.period.to })
  return api.post<OrganizationLedger>(`${organization(id)}/ledger/list`, {
    pageNumber: query.page,
    pageSize: query.size,
    searchTerm: query.search.trim() || undefined,
    filters,
  })
}

/** GET /api/admin/organizations/{id}/invoices/{invoiceId}/pdf: the invoice document. Needs `read_organizations`. */
export function downloadOrganizationInvoicePdf(id: string, invoiceId: string) {
  return api.get<Blob>(`${organization(id)}/invoices/${encodeURIComponent(invoiceId)}/pdf`, { responseType: 'blob' })
}

/** GET /api/admin/organizations/{id}/invoices/{invoiceId}: the invoice as issued. Needs `read_organizations`. */
export function getOrganizationInvoice(id: string, invoiceId: string) {
  return api.get<OrganizationInvoiceDetails>(`${organization(id)}/invoices/${encodeURIComponent(invoiceId)}`)
}

/** GET /api/admin/organizations/owner-email: free, an organization user's, or an admin's. Needs `create_organizations`. */
export function checkOwnerEmail(email: string) {
  return api.get<OwnerEmailCheck>('/api/admin/organizations/owner-email', { params: { email } })
}

/**
 * POST /api/admin/organizations/plan-options/list: a page of the plans on sale with a Cash price in the country's region,
 * by name. Search also matches application names. Needs `create_organizations`.
 */
export function listPlanOptions(countryCode: string, query: PlanOptionsQuery) {
  const filters: Record<string, unknown> = {}
  if (query.interval) filters.interval = [query.interval]
  if (query.seatBillingModel) filters.seatBillingModel = [query.seatBillingModel]
  if (query.hasTrial != null) filters.hasTrial = query.hasTrial
  return api.post<PlanOptionsPage>('/api/admin/organizations/plan-options/list', {
    pageNumber: query.page,
    pageSize: query.size,
    searchTerm: query.search.trim() || undefined,
    filters,
  }, { params: { countryCode } })
}

/** POST /api/admin/organizations: the organization, its owner, subscription, first invoice and welcome email. Needs `create_organizations`. */
export function createOrganization(request: CreateOrganizationRequest) {
  return api.post<CreatedOrganization>('/api/admin/organizations', request)
}

export interface ChoosePlanRequest {
  planId: string
  extras: { applicationFeatureId: string, quantity: number }[]
  reason: string
}

export interface ChoosePlanResult {
  subscriptionId: string
  subscriptionStatus: SubscriptionStatus
  isCurrent: boolean
  invoiceId: string
  invoiceNumber: string
  invoiceKind: InvoiceKind
  invoiceStatus: InvoiceStatus
  currency: CurrencyCode
  invoiceTotal: number
  dueOn: string
}

export interface FitCheckResult {
  errors: string[]
}

export interface UnusedAmountLine {
  description: string
  invoiceNumber: string
  invoiceKind: InvoiceKind
  periodStart: string
  periodLastDay: string
  amount: number
  remainingDays: number
  periodDays: number
  credit: number
}

export interface UnusedAmountPreview {
  currency: CurrencyCode | null
  total: number
  lines: UnusedAmountLine[]
}

/** POST /api/admin/organizations/{id}/choose-plan/fit-check: what the organization uses that does not fit in this plan and extras; empty when it fits. Fails when Company Suits does not answer. Needs `create_organizations`. */
export function checkPlanFit(id: string, request: { planId: string, extras: { applicationFeatureId: string, quantity: number }[] }) {
  return api.post<FitCheckResult>(`${organization(id)}/choose-plan/fit-check`, request)
}

/**
 * GET /api/admin/organizations/{id}/choose-plan/unused-amount: what changing plan would credit from the current
 * subscription, before anything is submitted. Empty unless the current subscription is Active. Needs `create_organizations`.
 */
export function previewUnusedAmount(id: string) {
  return api.get<UnusedAmountPreview>(`${organization(id)}/choose-plan/unused-amount`)
}

/**
 * POST /api/admin/organizations/{id}/choose-plan: restart a cancelled organization, or change plan for a Trialing,
 * Active or Grace one. Cancels the current subscription at once and creates the new one as current. Needs `create_organizations`.
 */
export function choosePlan(id: string, request: ChoosePlanRequest) {
  return api.post<ChoosePlanResult>(`${organization(id)}/choose-plan`, request)
}

export interface ExtrasOptionFeature {
  applicationFeatureId: string
  applicationName: string
  label: string
  included: number
  /** Extras already held for this period, paid or waiting for payment. */
  held: number
  moreAllowed: number
  step: number
  /** The price of one pack of `step` units for a whole period. */
  fullPackAmount: number
  /** One pack for the days left, as the invoice charges it. */
  packAmount: number
  usage?: number | null
}

export interface ExtrasOptions {
  /** Set when nothing can be bought, saying why. */
  blockedMessage?: string | null
  openInvoiceId?: string | null
  openInvoiceNumber?: string | null
  currency?: CurrencyCode | null
  periodStart?: string | null
  periodLastDay?: string | null
  daysLeft: number
  periodDays: number
  /** False when Company Suits was asked for its usage and did not answer. */
  usageAvailable: boolean
  features: ExtrasOptionFeature[]
}

export interface BuyExtrasResult {
  invoiceId: string
  invoiceNumber: string
  currency: CurrencyCode
  total: number
  dueOn: string
}

/** GET /api/admin/organizations/{id}/extras: what the Buy extras dialog offers for the rest of the current period. Needs `create_invoices`. */
export function getExtrasOptions(id: string) {
  return api.get<ExtrasOptions>(`${organization(id)}/extras`)
}

/**
 * POST /api/admin/organizations/{id}/extras: issues an extras invoice for the days left, payable until the next day,
 * and emails the owner. Only an Active subscription with no open extras invoice can buy. Needs `create_invoices`.
 */
export function buyExtras(id: string, extras: { applicationFeatureId: string, quantity: number }[]) {
  return api.post<BuyExtrasResult>(`${organization(id)}/extras`, { extras })
}

export interface SuitesOrganization {
  id: string
  name: string
  slug: string
  isActive: boolean
  createdAt: string
  ownerName?: string | null
  ownerEmail?: string | null
  /** The billing organization it is already linked to. */
  linkedOrganizationId?: string | null
  linkedOrganizationName?: string | null
}

export interface SuitesOrganizationList {
  items: SuitesOrganization[]
  totalItems: number
  pageNumber: number
  pageSize: number
}

export interface SuitesFeatureUsage {
  applicationFeatureId: string
  name: string
  used: number
  /** Empty when unlimited or not in the plan. */
  included?: number | null
  /** Included plus every extra the plan sells. */
  max?: number | null
  isUnlimited: boolean
  inPlan: boolean
  fits: boolean
}

export interface SuitesUsage {
  /** The subscription that would be sent to Company Suits. */
  status?: SubscriptionStatus | null
  canLink: boolean
  /** Why it can't be linked; empty when it can. */
  problems: string[]
  features: SuitesFeatureUsage[]
}

export interface SuitesSyncResult {
  synced: boolean
  syncedAt?: string | null
}

/** GET /api/admin/organizations/{id}/suites/organizations: organizations in Company Suits, each marked with the billing organization it is linked to. Needs `create_organizations`. */
export function listSuitesOrganizations(id: string, query: { search?: string, pageNumber?: number, pageSize?: number }) {
  return api.get<SuitesOrganizationList>(`${organization(id)}/suites/organizations`, { params: query })
}

/** GET /api/admin/organizations/{id}/suites/usage: a Company Suits organization's usage of every feature against this organization's plan; without suitesOrganizationId, the linked one. Needs `create_organizations`. */
export function getSuitesUsage(id: string, suitesOrganizationId?: string) {
  return api.get<SuitesUsage>(`${organization(id)}/suites/usage`, { params: suitesOrganizationId ? { suitesOrganizationId } : {} })
}

/** POST /api/admin/organizations/{id}/suites/link: links the organization, then asks Company Suits to read its subscription. The link stays when that fails (synced false). Needs `create_organizations`. */
export function linkSuites(id: string, suitesOrganizationId: string) {
  return api.post<SuitesSyncResult>(`${organization(id)}/suites/link`, { suitesOrganizationId })
}

/** POST /api/admin/organizations/{id}/suites/sync: asks Company Suits to read the subscription again. Needs `create_organizations`. */
export function syncSuites(id: string) {
  return api.post<SuitesSyncResult>(`${organization(id)}/suites/sync`, {})
}
