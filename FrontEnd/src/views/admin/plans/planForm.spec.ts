import type { CatalogApplication, PlanDetails } from '@/services/plans'
import type { Region } from '@/services/regions'
import { describe, expect, it } from 'vitest'
import { emptyForm, extraFeatures, formFromPlan, priceChanged, setIncluded, toRequest, validateStep } from './planForm'

const catalog: CatalogApplication[] = [{
  id: 'app-1',
  code: 'TIMELINKS',
  name: 'TimeLinks',
  features: [
    { id: 'users', code: 'USERS', name: 'Users', description: '', kind: 'Quota', unitLabel: 'users', isMandatory: true, isUsers: true },
    { id: 'export', code: 'EXPORT', name: 'Export', description: '', kind: 'Boolean', unitLabel: '', isMandatory: false, isUsers: false },
  ],
}]

const regions = [{
  id: 'pk', code: 'PK', name: 'Pakistan', currency: 'PKR', isActive: true, isDefault: true,
  countries: [], gateways: [], hasOnlineGateway: false, hasActiveOnlineGateway: false,
}] as Region[]

function plan(overrides: Partial<PlanDetails['currentVersion']> = {}): PlanDetails {
  return {
    id: 'plan-1', code: 'BUSINESS', name: 'Business', description: '', interval: 'Monthly',
    isActive: true, isPublic: true, isUnrestricted: false, hasSubscriptions: false, currentSubscriptionCount: 0,
    createdAt: '2026-12-01T00:00:00Z', rowVersion: 7,
    currentVersion: {
      id: 'v1', versionNumber: 1, status: 'Published', trialDays: 14, seatBillingModel: 'PerSeat',
      applications: [{
        applicationId: 'app-1',
        name: 'TimeLinks',
        features: [
          { applicationFeatureId: 'users', code: 'USERS', name: 'Users', kind: 'Quota', isMandatory: true, isEnabled: true, isUnlimited: false, quantity: 5, maxAdditionalQuantity: 10, additionalQuantityStep: 5 },
          { applicationFeatureId: 'export', code: 'EXPORT', name: 'Export', kind: 'Boolean', isMandatory: false, isEnabled: true, isUnlimited: false, quantity: null, maxAdditionalQuantity: 0, additionalQuantityStep: 1 },
        ],
      }],
      prices: [
        { id: 'old', regionId: 'pk', regionName: 'Pakistan', gatewayId: 'cash', gatewayName: 'Cash', currency: 'PKR', amount: 900, isActive: false, createdAt: '2026-12-01T00:00:00Z', deactivatedAt: '2026-12-05T00:00:00Z', isReplaced: true, extras: [{ applicationFeatureId: 'users', applicationName: 'TimeLinks', featureName: 'Users', amount: 90 }] },
        { id: 'new', regionId: 'pk', regionName: 'Pakistan', gatewayId: 'cash', gatewayName: 'Cash', currency: 'PKR', amount: 1000, isActive: true, createdAt: '2026-12-05T00:00:00Z', replacedPriceId: 'old', isReplaced: false, extras: [{ applicationFeatureId: 'users', applicationName: 'TimeLinks', featureName: 'Users', amount: 100 }] },
      ],
      ...overrides,
    },
  }
}

describe('planForm', () => {
  it('leaves out a feature\'s children when the feature is left out', () => {
    const catalog = ['projects', 'boards', 'client'].map(id => ({
      id, code: id, name: id, description: '', kind: 'Boolean' as const, unitLabel: '', isMandatory: false, isUsers: false,
      parentFeatureId: id === 'projects' ? null : 'projects',
    }))
    const app = emptyForm([{ id: 'suites', code: 'suites', name: 'Suites', features: catalog }]).apps[0]!
    const [projects, boards, client] = app.features
    for (const feature of app.features) setIncluded(app, feature, true)

    setIncluded(app, client!, false)
    expect([projects!.isEnabled, boards!.isEnabled]).toEqual([true, true])

    setIncluded(app, projects!, false)
    expect([boards!.isEnabled, client!.isEnabled]).toEqual([false, false])
  })

  it('starts a new plan with the users feature on and nothing included', () => {
    const form = emptyForm(catalog)
    expect(form.apps[0]!.included).toBe(false)
    expect(form.apps[0]!.features[0]).toMatchObject({ isEnabled: true, quantity: '1' })
    expect(form.apps[0]!.features[1]).toMatchObject({ isEnabled: false, quantity: '' })
  })

  it('shows the newest price of each gateway and lists the rows it replaced', () => {
    const form = formFromPlan(plan(), catalog)
    expect(form.prices).toHaveLength(1)
    expect(form.prices[0]).toMatchObject({ priceId: 'new', amount: '1000', extras: { users: '100' } })
    expect(form.prices[0]!.earlier.map(row => row.id)).toEqual(['old'])
  })

  it('asks for an extra price only for features that sell extras', () => {
    expect(extraFeatures(formFromPlan(plan(), catalog)).map(item => item.feature.applicationFeatureId)).toEqual(['users'])
  })

  it('checks each step', () => {
    const form = emptyForm(catalog)
    expect(validateStep('basics', form, regions)).toHaveProperty('plan-name')
    form.trialDays = '400'
    expect(validateStep('billing', form, regions)).toHaveProperty('plan-trial')

    form.apps[0]!.included = true
    form.apps[0]!.features[0]!.maxExtra = '7'
    form.apps[0]!.features[0]!.step = '5'
    expect(Object.values(validateStep('applications', form, regions))).toContain('Use a multiple of the pack size (5).')
  })

  it('refuses decimals in a currency that has none', () => {
    const form = formFromPlan(plan(), catalog)
    form.prices[0]!.amount = '1000.50'
    expect(Object.values(validateStep('prices', form, regions))).toContain('PKR amounts have no decimals.')
  })

  it('sends a draft whole, with off features carrying no quantity', () => {
    const form = emptyForm(catalog)
    form.name = ' Starter '
    form.apps[0]!.included = true
    const request = toRequest(form, { published: false })
    expect(request.name).toBe('Starter')
    expect(request.currentVersion!.applications).toEqual([{
      applicationId: 'app-1',
      features: [
        { applicationFeatureId: 'users', isEnabled: true, isUnlimited: false, quantity: 1, maxAdditionalQuantity: 0, additionalQuantityStep: 1 },
        { applicationFeatureId: 'export', isEnabled: false, isUnlimited: false, quantity: null, maxAdditionalQuantity: 0, additionalQuantityStep: 1 },
      ],
    }])
  })

  it('sends a published plan without applications and with only changed prices', () => {
    const form = formFromPlan(plan(), catalog)
    expect(toRequest(form, { published: true, rowVersion: 7 }).currentVersion).toMatchObject({ applications: undefined, prices: [] })

    form.prices[0]!.extras.users = '120'
    expect(priceChanged(form, form.prices[0]!)).toBe(true)
    const request = toRequest(form, { published: true, rowVersion: 7 })
    expect(request.rowVersion).toBe(7)
    expect(request.currentVersion!.prices).toEqual([{ regionId: 'pk', gatewayId: 'cash', amount: 1000, extras: [{ applicationFeatureId: 'users', amount: 120 }] }])
  })
})
