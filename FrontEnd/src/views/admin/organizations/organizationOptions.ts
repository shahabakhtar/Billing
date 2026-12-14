import type { FilterOption } from '@/components/data/types'
import type { StatusTone } from '@/components/display/status'
import type { CompanySize, Industry, InvoiceKind, InvoiceStatus, ReferralSource, SubscriptionStatus } from '@/services/organizations'
import { formatDate } from '@/lib/date'

export const companySizeOptions: { value: CompanySize, label: string }[] = [
  { value: 'From1To10', label: '1–10 people' },
  { value: 'From11To50', label: '11–50 people' },
  { value: 'From51To200', label: '51–200 people' },
  { value: 'From201To500', label: '201–500 people' },
  { value: 'From501To1000', label: '501–1,000 people' },
  { value: 'Over1000', label: '1,000+ people' },
]

export const industryOptions: { value: Industry, label: string }[] = [
  { value: 'SoftwareAndIt', label: 'Software and IT' },
  { value: 'MarketingAndAdvertising', label: 'Marketing and advertising' },
  { value: 'EcommerceAndRetail', label: 'E-commerce and retail' },
  { value: 'FinanceAndInsurance', label: 'Finance and insurance' },
  { value: 'Healthcare', label: 'Healthcare' },
  { value: 'Education', label: 'Education' },
  { value: 'ConsultingAndServices', label: 'Consulting and services' },
  { value: 'MediaAndEntertainment', label: 'Media and entertainment' },
  { value: 'NonProfit', label: 'Non-profit' },
  { value: 'Other', label: 'Other' },
]

export const referralOptions: { value: ReferralSource, label: string }[] = [
  { value: 'GoogleSearch', label: 'Google search' },
  { value: 'SocialMedia', label: 'Social media' },
  { value: 'LinkedIn', label: 'LinkedIn' },
  { value: 'YouTube', label: 'YouTube' },
  { value: 'FriendOrColleague', label: 'Friend or colleague' },
  { value: 'BlogOrArticle', label: 'Blog or article' },
  { value: 'Event', label: 'Event' },
  { value: 'Other', label: 'Other' },
]

export const labelOf = <T extends string>(options: { value: T, label: string }[], value?: T | null) =>
  options.find(option => option.value === value)?.label ?? ''

const subscriptionStatuses: Record<SubscriptionStatus, { label: string, tone: StatusTone }> = {
  Trialing: { label: 'Trialing', tone: 'info' },
  Active: { label: 'Active', tone: 'success' },
  Grace: { label: 'Grace', tone: 'warning' },
  PastDue: { label: 'Past due', tone: 'warning' },
  Pending: { label: 'Pending', tone: 'warning' },
  Suspended: { label: 'Suspended', tone: 'danger' },
  Canceled: { label: 'Canceled', tone: 'neutral' },
  Superseded: { label: 'Superseded', tone: 'neutral' },
  Renewed: { label: 'Renewed', tone: 'neutral' },
}

export const subscriptionStatus = (status: SubscriptionStatus) => subscriptionStatuses[status]

/** The statuses a current subscription can have, for the list filter. */
export const subscriptionStatusOptions: FilterOption<SubscriptionStatus>[] = (['Trialing', 'Active', 'Pending', 'Grace', 'PastDue', 'Suspended'] as const)
  .map(value => ({ value, label: subscriptionStatuses[value].label, tone: subscriptionStatuses[value].tone }))

const invoiceStatuses: Record<InvoiceStatus, { label: string, tone: StatusTone }> = {
  Open: { label: 'Open', tone: 'info' },
  Overdue: { label: 'Overdue', tone: 'danger' },
  PartiallyPaid: { label: 'Partly paid', tone: 'warning' },
  Paid: { label: 'Paid', tone: 'success' },
  Expired: { label: 'Expired', tone: 'neutral' },
  Voided: { label: 'Void', tone: 'neutral' },
  Cancelled: { label: 'Cancelled', tone: 'neutral' },
}

export const invoiceStatus = (status: InvoiceStatus) => invoiceStatuses[status]

export const invoiceStatusOptions = (Object.keys(invoiceStatuses) as InvoiceStatus[]).map(value => ({ value, label: invoiceStatuses[value].label, tone: invoiceStatuses[value].tone }))

export const invoiceKindLabels: Record<InvoiceKind, string> = { First: 'First', Renewal: 'Renewal', Extras: 'Extras', PlanChange: 'Plan change', Manual: 'Manual' }

export const invoiceKindOptions = (Object.keys(invoiceKindLabels) as InvoiceKind[]).map(value => ({ value, label: invoiceKindLabels[value] }))

/** A date-only value from the API ("2026-12-27") read as that calendar day wherever the browser is. */
export const formatDay = (value?: string | null) => formatDate(value ? `${value.slice(0, 10)}T00:00:00` : null)

/** Whole days from today until a date-only value; 0 when it has passed. */
export function daysUntil(value: string | null | undefined, now = new Date()) {
  if (!value) return 0
  const target = new Date(`${value.slice(0, 10)}T00:00:00`)
  const today = new Date(now.getFullYear(), now.getMonth(), now.getDate())
  return Math.max(0, Math.round((target.getTime() - today.getTime()) / 86_400_000))
}

/** "Indus Logistics" → "IL". */
export const monogram = (name: string) => name.trim().split(/\s+/).slice(0, 2).map(word => word[0]?.toUpperCase() ?? '').join('') || '?'
