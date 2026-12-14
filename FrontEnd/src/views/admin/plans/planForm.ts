import type { CurrencyCode } from '@/lib/currencies'
import type { Region } from '@/services/regions'
import type {
  BillingInterval,
  CatalogApplication,
  PlanDetails,
  PlanPrice,
  SavePlanFeature,
  SavePlanPrice,
  SavePlanRequest,
  SeatBillingModel,
} from '@/services/plans'
import { findCurrency } from '@/lib/currencies'

export type StepKey = 'basics' | 'billing' | 'applications' | 'prices'

export const steps: { key: StepKey, label: string, description: string }[] = [
  { key: 'basics', label: 'Basics', description: 'Name and who can choose it' },
  { key: 'billing', label: 'Billing', description: 'Interval, trial and users' },
  { key: 'applications', label: 'Applications', description: 'What the plan includes' },
  { key: 'prices', label: 'Prices', description: 'Per region and gateway' },
]

/** The publish check names steps by these. */
export const stepFromCheck: Record<string, StepKey> = { Basics: 'basics', Applications: 'applications', Prices: 'prices' }

/** Server error keys and the step that shows them. */
export const stepFromErrorKey: Record<string, StepKey> = {
  name: 'basics',
  code: 'basics',
  description: 'basics',
  ispublic: 'basics',
  interval: 'billing',
  trialdays: 'billing',
  seatbillingmodel: 'billing',
  applications: 'applications',
  prices: 'prices',
}

export interface FeatureForm {
  applicationFeatureId: string
  name: string
  description: string
  kind: 'Boolean' | 'Quota'
  unitLabel: string
  isMandatory: boolean
  isUsers: boolean
  /** The feature of the same application that must be included for this one to be. */
  parentFeatureId?: string | null
  isEnabled: boolean
  isUnlimited: boolean
  quantity: string
  maxExtra: string
  step: string
}

export interface AppForm {
  applicationId: string
  name: string
  included: boolean
  features: FeatureForm[]
}

export interface PriceForm {
  regionId: string
  gatewayId: string
  /** The saved row, when there is one. */
  priceId?: string
  isActive: boolean
  amount: string
  extras: Record<string, string>
  /** The saved amounts, to tell a published plan's changed prices from unchanged ones. */
  savedAmount?: string
  savedExtras?: Record<string, string>
  /** Older rows this price replaced, newest first. */
  earlier: PlanPrice[]
}

export interface PlanForm {
  name: string
  code: string
  description: string
  isPublic: boolean
  interval: BillingInterval
  trialDays: string
  seatBillingModel: SeatBillingModel
  apps: AppForm[]
  prices: PriceForm[]
}

export type FormErrors = Record<string, string>

function featureForm(feature: CatalogApplication['features'][number]): FeatureForm {
  const enabled = feature.isMandatory || feature.isUsers
  return {
    applicationFeatureId: feature.id,
    name: feature.name,
    description: feature.description,
    kind: feature.kind,
    unitLabel: feature.unitLabel,
    isMandatory: feature.isMandatory,
    isUsers: feature.isUsers,
    parentFeatureId: feature.parentFeatureId,
    isEnabled: enabled,
    isUnlimited: false,
    quantity: feature.kind === 'Quota' ? (feature.isUsers ? '1' : '0') : '',
    maxExtra: '0',
    step: '1',
  }
}

export function emptyForm(catalog: CatalogApplication[]): PlanForm {
  return {
    name: '',
    code: '',
    description: '',
    isPublic: true,
    interval: 'Monthly',
    trialDays: '0',
    seatBillingModel: 'PerSeat',
    apps: catalog.map(application => ({
      applicationId: application.id,
      name: application.name,
      included: false,
      features: application.features.map(featureForm),
    })),
    prices: [],
  }
}

const text = (value: number | null | undefined) => value == null ? '' : String(value)

/** The plan as the form edits it. Each region and gateway shows its newest row; rows it replaced are listed as earlier. */
export function formFromPlan(plan: PlanDetails, catalog: CatalogApplication[]): PlanForm {
  const form = emptyForm(catalog)
  form.name = plan.name
  form.code = plan.code
  form.description = plan.description ?? ''
  form.isPublic = plan.isPublic
  form.interval = plan.interval
  form.trialDays = String(plan.currentVersion.trialDays)
  form.seatBillingModel = plan.currentVersion.seatBillingModel

  for (const saved of plan.currentVersion.applications) {
    let app = form.apps.find(item => item.applicationId === saved.applicationId)
    if (!app) {
      // The application was switched off after the plan included it: keep it so nothing is lost.
      app = { applicationId: saved.applicationId, name: saved.name, included: true, features: [] }
      form.apps.push(app)
    }
    app.included = true
    for (const feature of saved.features) {
      let row = app.features.find(item => item.applicationFeatureId === feature.applicationFeatureId)
      if (!row) {
        row = {
          applicationFeatureId: feature.applicationFeatureId,
          name: feature.name,
          description: '',
          kind: feature.kind,
          unitLabel: '',
          isMandatory: feature.isMandatory,
          isUsers: false,
          isEnabled: false,
          isUnlimited: false,
          quantity: '',
          maxExtra: '0',
          step: '1',
        }
        app.features.push(row)
      }
      row.isEnabled = feature.isEnabled
      row.isUnlimited = feature.isUnlimited
      row.quantity = feature.kind === 'Quota' ? text(feature.quantity) : ''
      row.maxExtra = String(feature.maxAdditionalQuantity)
      row.step = String(feature.additionalQuantityStep)
    }
  }

  const groups = new Map<string, PlanPrice[]>()
  for (const price of plan.currentVersion.prices) {
    const key = `${price.regionId}/${price.gatewayId}`
    groups.set(key, [...(groups.get(key) ?? []), price])
  }
  for (const rows of groups.values()) {
    const sorted = [...rows].sort((a, b) => b.createdAt.localeCompare(a.createdAt))
    const current = sorted.find(row => !row.isReplaced) ?? sorted[0]!
    const extras = Object.fromEntries(current.extras.map(extra => [extra.applicationFeatureId, String(extra.amount)]))
    form.prices.push({
      regionId: current.regionId,
      gatewayId: current.gatewayId,
      priceId: current.id,
      isActive: current.isActive,
      amount: String(current.amount),
      extras,
      savedAmount: String(current.amount),
      savedExtras: { ...extras },
      earlier: sorted.filter(row => row !== current),
    })
  }
  return form
}

/** Features of included applications that sell extras: each price needs an extra price for them. */
export function extraFeatures(form: PlanForm) {
  return form.apps.filter(app => app.included).flatMap(app => app.features
    .filter(feature => feature.isEnabled && feature.kind === 'Quota' && !feature.isUnlimited && Number(feature.maxExtra) > 0)
    .map(feature => ({ applicationName: app.name, feature })))
}

const wholeNumber = /^\d+$/

export const parentOf = (app: AppForm, feature: FeatureForm) => app.features.find(item => item.applicationFeatureId === feature.parentFeatureId)

/** Includes or leaves out a feature. Leaving out a parent leaves out its children too, like a permission. */
export function setIncluded(app: AppForm, feature: FeatureForm, included: boolean) {
  feature.isEnabled = included
  if (included) return
  for (const child of app.features.filter(item => item.parentFeatureId === feature.applicationFeatureId)) child.isEnabled = false
}

/** Required features, such as users, always have a set quantity. */
export const canBeUnlimited = (feature: FeatureForm) => !feature.isMandatory && !feature.isUsers

/** The line under each step's name in the stepper. */
export function stepSummary(step: StepKey, form: PlanForm): string {
  if (step === 'basics') {
    const name = form.name.trim()
    const code = form.code.trim().toUpperCase()
    return name ? (code ? `${name}, ${code}` : name) : 'Name and who can choose it'
  }
  if (step === 'billing') {
    const trial = Number(form.trialDays) > 0 ? `${Number(form.trialDays)}-day trial` : 'no trial'
    return `${form.interval}, ${trial}, ${form.seatBillingModel === 'PerSeat' ? 'per seat' : 'bundle'}`
  }
  if (step === 'applications') {
    const count = form.apps.filter(app => app.included).length
    return count ? `${count} ${count === 1 ? 'application' : 'applications'}` : 'Applications and features'
  }
  const regions = new Set(form.prices.map(price => price.regionId)).size
  return form.prices.length
    ? `${form.prices.length} ${form.prices.length === 1 ? 'price' : 'prices'} in ${regions} ${regions === 1 ? 'region' : 'regions'}`
    : 'A price for each region and gateway'
}

function moneyError(value: string, currency: CurrencyCode | undefined, what: string): string | undefined {
  const trimmed = value.trim()
  if (!trimmed) return `Enter ${what}.`
  if (!/^\d+(\.\d+)?$/.test(trimmed)) return `Enter ${what} as a number, 0 or more.`
  const decimals = currency ? (findCurrency(currency)?.decimals ?? 2) : 2
  const fraction = trimmed.split('.')[1] ?? ''
  if (fraction.length > decimals)
    return decimals === 0 ? `${currency} amounts have no decimals.` : `Use at most ${decimals} decimal places.`
  return undefined
}

export const fieldId = {
  feature: (appId: string, featureId: string, field: string) => `feature-${appId}-${featureId}-${field}`,
  price: (regionId: string, gatewayId: string) => `price-${regionId}-${gatewayId}`,
  extra: (regionId: string, gatewayId: string, featureId: string) => `extra-${regionId}-${gatewayId}-${featureId}`,
}

/** Errors for one step, by field id. An empty object means the step is valid. */
export function validateStep(step: StepKey, form: PlanForm, regions: Region[]): FormErrors {
  const errors: FormErrors = {}
  if (step === 'basics') {
    const name = form.name.trim()
    if (!name) errors['plan-name'] = 'Enter a plan name.'
    else if (name.length > 100) errors['plan-name'] = 'Use 100 characters or fewer.'
    if (form.code.trim().length > 40) errors['plan-code'] = 'Use 40 characters or fewer.'
    if (form.description.length > 1000) errors['plan-description'] = 'Use 1000 characters or fewer.'
  }

  if (step === 'billing') {
    const trial = form.trialDays.trim()
    if (!wholeNumber.test(trial) || Number(trial) > 365) errors['plan-trial'] = 'Enter trial days from 0 to 365.'
  }

  if (step === 'applications') {
    if (!form.apps.some(app => app.included)) errors['plan-apps'] = 'Include at least one application.'
    for (const app of form.apps.filter(item => item.included)) {
      for (const feature of app.features.filter(item => item.isEnabled && item.kind === 'Quota' && !item.isUnlimited)) {
        const id = (field: string) => fieldId.feature(app.applicationId, feature.applicationFeatureId, field)
        const least = feature.isUsers ? 1 : 0
        if (!wholeNumber.test(feature.quantity.trim()) || Number(feature.quantity) < least)
          errors[id('quantity')] = `Enter ${least} or more${canBeUnlimited(feature) ? ', or tick Unlimited' : ''}.`
        const most = feature.maxExtra.trim()
        const pack = feature.step.trim()
        if (!wholeNumber.test(most)) errors[id('extra')] = 'Enter 0 or more.'
        if (!wholeNumber.test(pack) || Number(pack) < 1) errors[id('step')] = 'Enter at least 1.'
        else if (wholeNumber.test(most) && Number(most) % Number(pack) !== 0)
          errors[id('extra')] = `Use a multiple of the pack size (${pack}).`
      }
    }
  }

  if (step === 'prices') {
    const extras = extraFeatures(form)
    for (const price of form.prices.filter(item => item.isActive)) {
      const currency = regions.find(region => region.id === price.regionId)?.currency
      const amountError = moneyError(price.amount, currency, 'the plan price')
      if (amountError) errors[fieldId.price(price.regionId, price.gatewayId)] = amountError
      for (const { feature } of extras) {
        const extraError = moneyError(price.extras[feature.applicationFeatureId] ?? '', currency, 'the extra price')
        if (extraError) errors[fieldId.extra(price.regionId, price.gatewayId, feature.applicationFeatureId)] = extraError
      }
    }
  }
  return errors
}

function samePrice(price: PriceForm, extras: string[]) {
  if (price.savedAmount === undefined || Number(price.amount) !== Number(price.savedAmount)) return false
  return extras.every(id => Number(price.extras[id] ?? '') === Number(price.savedExtras?.[id] ?? NaN))
}

/** True when a saved price's amounts were edited. */
export function priceChanged(form: PlanForm, price: PriceForm) {
  return price.priceId !== undefined && !samePrice(price, extraFeatures(form).map(item => item.feature.applicationFeatureId))
}

/**
 * The whole plan to save. A published plan sends no applications (they are locked) and only its new or changed
 * prices: the backend leaves the rest untouched, and switching a price off is its own action.
 */
export function toRequest(form: PlanForm, options: { published: boolean, rowVersion?: number }): SavePlanRequest {
  const extraIds = extraFeatures(form).map(item => item.feature.applicationFeatureId)
  const toPrice = (price: PriceForm): SavePlanPrice => ({
    regionId: price.regionId,
    gatewayId: price.gatewayId,
    amount: Number(price.amount),
    extras: extraIds.map(id => ({ applicationFeatureId: id, amount: Number(price.extras[id]) })),
  })
  const prices = options.published
    ? form.prices.filter(price => price.isActive && (price.priceId === undefined || !samePrice(price, extraIds))).map(toPrice)
    : form.prices.map(toPrice)

  return {
    name: form.name.trim(),
    code: form.code.trim() || null,
    description: form.description.trim() || null,
    interval: form.interval,
    isPublic: form.isPublic,
    rowVersion: options.rowVersion,
    currentVersion: {
      trialDays: Number(form.trialDays),
      seatBillingModel: form.seatBillingModel,
      applications: options.published
        ? undefined
        : form.apps.filter(app => app.included).map(app => ({
            applicationId: app.applicationId,
            features: app.features.map((feature): SavePlanFeature => {
              const quota = feature.isEnabled && feature.kind === 'Quota' && !feature.isUnlimited
              return {
                applicationFeatureId: feature.applicationFeatureId,
                isEnabled: feature.isEnabled,
                isUnlimited: feature.isEnabled && feature.kind === 'Quota' && feature.isUnlimited,
                quantity: quota ? Number(feature.quantity) : null,
                maxAdditionalQuantity: quota ? Number(feature.maxExtra) : 0,
                additionalQuantityStep: quota ? Number(feature.step) : 1,
              }
            }),
          })),
      prices,
    },
  }
}
