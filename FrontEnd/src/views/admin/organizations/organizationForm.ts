import type { CompanySize, CreateOrganizationRequest, Industry, OwnerEmailCheck, PlanOption, PlanOptionFeature, ReferralSource } from '@/services/organizations'
import type { BillingInterval } from '@/services/plans'

export type StepKey = 'organization' | 'about' | 'owner' | 'plan' | 'extras' | 'review'
export type FormErrors = Record<string, string>

export const steps: { key: StepKey, label: string }[] = [
  { key: 'organization', label: 'Organization' },
  { key: 'about', label: 'About' },
  { key: 'owner', label: 'Owner' },
  { key: 'plan', label: 'Plan' },
  { key: 'extras', label: 'Extras' },
  { key: 'review', label: 'Review' },
]

export interface OrganizationForm {
  name: string
  legalName: string
  registrationNumber: string
  email: string
  phoneNumber: string
  website: string
  countryCode: string
  address: { line1: string, line2: string, city: string, state: string, postalCode: string }
  companySize: CompanySize | null
  industry: Industry | null
  referralSource: ReferralSource | null
  owner: { firstName: string, lastName: string, email: string }
  planId: string
  /** Extra units by application feature id, as typed; see extraQuantity. */
  extras: Record<string, string>
}

/** The typed extra units of a feature: a whole number, or 0 when the box is empty or holds something else. */
export function extraQuantity(extras: Record<string, string>, featureId: string) {
  const text = (extras[featureId] ?? '').trim()
  return /^\d+$/.test(text) ? Number(text) : 0
}

/** The id of a feature's extras box, which also keys its error. */
export const extraFieldId = (featureId: string) => `extra-${featureId}`

export const emptyForm = (): OrganizationForm => ({
  name: '',
  legalName: '',
  registrationNumber: '',
  email: '',
  phoneNumber: '',
  website: '',
  countryCode: '',
  address: { line1: '', line2: '', city: '', state: '', postalCode: '' },
  companySize: null,
  industry: null,
  referralSource: null,
  owner: { firstName: '', lastName: '', email: '' },
  planId: '',
  extras: {},
})

const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
const hasAddress = (form: OrganizationForm) => Object.values(form.address).some(value => value.trim())

/** The errors of one step, keyed by the id of the field that shows them. */
export function validateStep(key: StepKey, form: OrganizationForm, ownerCheck?: OwnerEmailCheck | null, plan?: PlanOption | null): FormErrors {
  const errors: FormErrors = {}
  if (key === 'organization') {
    if (!form.name.trim()) errors['org-name'] = 'Enter the organization\'s name.'
    if (form.email.trim() && !emailPattern.test(form.email.trim())) errors['org-email'] = 'Enter an email like name@company.com.'
    if (!form.countryCode) errors['org-country'] = 'Choose a country.'
    if (hasAddress(form) && !form.address.line1.trim()) errors['org-address-line1'] = 'Enter the street address, or clear the address.'
    if (hasAddress(form) && !form.address.city.trim()) errors['org-address-city'] = 'Enter the city, or clear the address.'
  }
  if (key === 'about') {
    if (!form.companySize) errors['org-size'] = 'Choose the company size.'
    if (!form.industry) errors['org-industry'] = 'Choose an industry.'
  }
  if (key === 'owner') {
    const email = form.owner.email.trim()
    if (!email) errors['owner-email'] = 'Enter the owner\'s email.'
    else if (!emailPattern.test(email)) errors['owner-email'] = 'Enter an email like name@company.com.'
    else if (ownerCheck?.status === 'Admin') errors['owner-email'] = 'This email belongs to an admin of this portal. Use another email for the owner.'
    if (ownerCheck?.status !== 'OrganizationUser') {
      if (!form.owner.firstName.trim()) errors['owner-first-name'] = 'Enter the owner\'s first name.'
      if (!form.owner.lastName.trim()) errors['owner-last-name'] = 'Enter the owner\'s last name.'
    }
  }
  if (key === 'plan' && !form.planId) errors['org-plan'] = 'Choose a plan.'
  if (key === 'extras') {
    for (const { feature } of extraFeatures(plan ?? null)) {
      const error = extraError(form.extras[feature.applicationFeatureId], feature)
      if (error) errors[extraFieldId(feature.applicationFeatureId)] = error
    }
  }
  return errors
}

// The same limits the server checks: a whole number, at most the plan's maximum, in packs of its step.
function extraError(value: string | undefined, feature: PlanOptionFeature) {
  const text = (value ?? '').trim()
  if (!text) return null
  if (!/^\d+$/.test(text)) return 'Enter a whole number, such as 5, or leave it empty.'
  const quantity = Number(text)
  const step = Math.max(1, feature.additionalQuantityStep)
  if (quantity > feature.maxAdditionalQuantity) return `The plan allows up to ${feature.maxAdditionalQuantity} extra ${unitLabel(feature)}.`
  if (quantity % step) return `Buy in packs of ${step}: ${step}, ${step * 2}, ${step * 3} and so on.`
  return null
}

/** Server error keys and the step and field that show them. */
export const fieldFromErrorKey: Record<string, { step: StepKey, field: string }> = {
  'name': { step: 'organization', field: 'org-name' },
  'legalName': { step: 'organization', field: 'org-legal-name' },
  'registrationNumber': { step: 'organization', field: 'org-registration' },
  'email': { step: 'organization', field: 'org-email' },
  'phoneNumber': { step: 'organization', field: 'org-phone' },
  'website': { step: 'organization', field: 'org-website' },
  'countryCode': { step: 'organization', field: 'org-country' },
  'address.line1': { step: 'organization', field: 'org-address-line1' },
  'address.line2': { step: 'organization', field: 'org-address-line2' },
  'address.city': { step: 'organization', field: 'org-address-city' },
  'address.state': { step: 'organization', field: 'org-address-state' },
  'address.postalCode': { step: 'organization', field: 'org-address-postal' },
  'companySize': { step: 'about', field: 'org-size' },
  'industry': { step: 'about', field: 'org-industry' },
  'referralSource': { step: 'about', field: 'org-referral' },
  'owner.firstName': { step: 'owner', field: 'owner-first-name' },
  'owner.lastName': { step: 'owner', field: 'owner-last-name' },
  'owner.email': { step: 'owner', field: 'owner-email' },
  'planId': { step: 'plan', field: 'org-plan' },
  'extras': { step: 'extras', field: 'org-extras' },
}

export function toRequest(form: OrganizationForm, plan: PlanOption | null, ownerCheck?: OwnerEmailCheck | null): CreateOrganizationRequest {
  const text = (value: string) => value.trim() || undefined
  const existing = ownerCheck?.status === 'OrganizationUser'
  return {
    name: form.name.trim(),
    legalName: text(form.legalName),
    registrationNumber: text(form.registrationNumber),
    email: text(form.email),
    phoneNumber: text(form.phoneNumber),
    website: text(form.website),
    countryCode: form.countryCode,
    companySize: form.companySize,
    industry: form.industry,
    referralSource: form.referralSource,
    address: hasAddress(form)
      ? { line1: text(form.address.line1), line2: text(form.address.line2), city: text(form.address.city), state: text(form.address.state), postalCode: text(form.address.postalCode) }
      : null,
    owner: {
      firstName: existing ? ownerCheck!.firstName ?? '' : form.owner.firstName.trim(),
      lastName: existing ? ownerCheck!.lastName ?? '' : form.owner.lastName.trim(),
      email: form.owner.email.trim(),
    },
    planId: form.planId,
    extras: extraFeatures(plan)
      .map(item => ({ applicationFeatureId: item.feature.applicationFeatureId, quantity: extraQuantity(form.extras, item.feature.applicationFeatureId) }))
      .filter(extra => extra.quantity > 0),
  }
}

/** Whole packs for a number of extra units; a part pack counts as a whole one (BillingPricing.Packs on the server). */
export function extraPacks(units: number, step: number) {
  const size = Math.max(1, step)
  return Math.ceil(Math.max(0, units) / size)
}

/** The extra price is the price of one pack of the feature's step. */
export function extrasAmount(units: number, feature: { additionalQuantityStep: number, extraPackAmount?: number | null }) {
  return extraPacks(units, feature.additionalQuantityStep) * (feature.extraPackAmount ?? 0)
}

/** "a pack of 10 users", or "each" when extras are sold one by one. */
export function packText(feature: { additionalQuantityStep: number, unitLabel: string, name: string }) {
  return feature.additionalQuantityStep > 1 ? `a pack of ${feature.additionalQuantityStep} ${unitLabel(feature)}` : 'each'
}

/** The plan's features that sell extras, with their application. */
export function extraFeatures(plan: PlanOption | null) {
  if (!plan) return []
  return plan.applications.flatMap(application => application.features
    .filter(feature => feature.extraPackAmount != null && feature.maxAdditionalQuantity > 0 && !feature.isUnlimited)
    .map(feature => ({ application: application.name, feature })))
}

/** "users" for a feature with a unit label, else its name in lower case (as the server labels invoice lines). */
export const unitLabel = (feature: Pick<PlanOptionFeature, 'unitLabel' | 'name'>) => feature.unitLabel.trim() || feature.name.toLowerCase()

/** What a feature includes, as the plan list and review show it: "10 users", "Unlimited projects", "Included". */
export function includedText(feature: PlanOptionFeature) {
  if (feature.kind === 'Boolean') return 'Included'
  if (feature.isUnlimited) return `Unlimited ${unitLabel(feature)}`
  return `${feature.quantity ?? 0} ${unitLabel(feature)}`
}

// Period dates, mirroring BillingPeriod on the server: a month is 30 or 31 days by the start's month, February 30.
const day = 86_400_000
const toDay = (date: Date) => new Date(Date.UTC(date.getUTCFullYear(), date.getUTCMonth(), date.getUTCDate()))
const addDays = (date: Date, days: number) => new Date(date.getTime() + days * day)
const monthLength = (month: number) => [2, 4, 6, 9, 11].includes(month) ? 30 : 31

function containsLeapDay(start: Date) {
  const end = addDays(start, 366)
  for (let year = start.getUTCFullYear(); year <= end.getUTCFullYear(); year++) {
    if (!(year % 4 === 0 && (year % 100 !== 0 || year % 400 === 0))) continue
    const leap = new Date(Date.UTC(year, 1, 29))
    if (leap >= start && leap < end) return true
  }
  return false
}

export function nextStart(start: Date, interval: BillingInterval) {
  return addDays(start, interval === 'Monthly' ? monthLength(start.getUTCMonth() + 1) : containsLeapDay(start) ? 366 : 365)
}

export const toDateOnly = (date: Date) => date.toISOString().slice(0, 10)

export interface InvoiceEstimate {
  lines: { description: string, quantity: number, unitAmount: number, total: number }[]
  total: number
  status: 'Trialing' | 'Pending' | 'Active'
  /** The last trial day, when there is a trial. */
  trialLastDay: string | null
  dueOn: string
  payableUntil: string
  paidOnCreate: boolean
}

/** The first invoice and how the subscription starts, by the same rules as the server (FirstInvoiceTerms). */
export function estimateFirstInvoice(plan: PlanOption, extras: Record<string, string>, now = new Date()): InvoiceEstimate {
  const lines = [{ description: `${plan.name}, ${plan.interval === 'Monthly' ? 'monthly' : 'yearly'}`, quantity: 1, unitAmount: plan.amount, total: plan.amount }]
  for (const { application, feature } of extraFeatures(plan)) {
    const quantity = extraQuantity(extras, feature.applicationFeatureId)
    if (quantity <= 0) continue
    const step = feature.additionalQuantityStep
    const packs = extraPacks(quantity, step)
    const packWords = step > 1 ? `, ${packs} ${packs === 1 ? 'pack' : 'packs'} of ${step}` : ''
    lines.push({ description: `${application}, extra ${unitLabel(feature)}${packWords}`, quantity: packs, unitAmount: feature.extraPackAmount!, total: extrasAmount(quantity, feature) })
  }
  const total = lines.reduce((sum, line) => sum + line.total, 0)
  const today = toDay(now)
  const trial = total > 0 && plan.trialDays > 0
  const due = addDays(today, trial ? plan.trialDays : total === 0 ? 0 : 7)
  return {
    lines,
    total,
    status: total === 0 ? 'Active' : trial ? 'Trialing' : 'Pending',
    trialLastDay: trial ? toDateOnly(addDays(due, -1)) : null,
    dueOn: toDateOnly(due),
    payableUntil: toDateOnly(due),
    paidOnCreate: total === 0,
  }
}

/** Short text under each step in the step bar. */
export function stepSummary(key: StepKey, form: OrganizationForm, plan: PlanOption | null, countryName: string) {
  switch (key) {
    case 'organization': return [form.name.trim(), countryName].filter(Boolean).join(', ') || 'Name and country'
    case 'about': return form.companySize && form.industry ? 'Size and industry chosen' : 'Size and industry'
    case 'owner': return form.owner.email.trim() || 'Their first user'
    case 'plan': return plan?.name ?? 'What they subscribe to'
    case 'extras': {
      const count = Object.keys(form.extras).filter(id => extraQuantity(form.extras, id) > 0).length
      return count ? `${count} ${count === 1 ? 'extra' : 'extras'}` : 'Optional'
    }
    case 'review': return 'Check and create'
  }
}
