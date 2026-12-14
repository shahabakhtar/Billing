import type { PlanOption } from '@/services/organizations'
import { describe, expect, it } from 'vitest'
import { emptyForm, estimateFirstInvoice, nextStart, toDateOnly, toRequest, validateStep } from './organizationForm'

function plan(overrides: Partial<PlanOption> = {}): PlanOption {
  return {
    id: 'business', name: 'Business', description: '', interval: 'Monthly', isPublic: true, isUnrestricted: false, trialDays: 0,
    seatBillingModel: 'SeatBundle', priceId: 'price', currency: 'PKR', amount: 9500,
    applications: [{
      applicationId: 'suites',
      name: 'Suites',
      features: [
        { applicationFeatureId: 'users', code: 'users', name: 'Users', kind: 'Quota', unitLabel: 'users', isUnlimited: false, quantity: 10, maxAdditionalQuantity: 20, additionalQuantityStep: 5, extraUnitAmount: 800 },
        { applicationFeatureId: 'boards', code: 'boards', name: 'Boards', kind: 'Quota', unitLabel: '', isUnlimited: true, maxAdditionalQuantity: 0, additionalQuantityStep: 1 },
      ],
    }],
    ...overrides,
  }
}

const today = new Date(Date.UTC(2026, 11, 13, 15))

describe('estimateFirstInvoice', () => {
  it('bills the plan and the extras, due today when there is no trial', () => {
    const invoice = estimateFirstInvoice(plan(), { users: '5' }, today)

    expect(invoice.lines.map(line => line.total)).toEqual([9500, 4000])
    expect(invoice.total).toBe(13500)
    expect(invoice.status).toBe('Pending')
    expect(invoice.dueOn).toBe('2026-12-13')
    // December has 31 days, so the payable window ends 30 days later.
    expect(invoice.payableUntil).toBe('2027-01-12')
    expect(invoice.trialLastDay).toBeNull()
  })

  it('starts a trial and makes the invoice due when it ends', () => {
    const invoice = estimateFirstInvoice(plan({ trialDays: 14 }), {}, today)

    expect(invoice.status).toBe('Trialing')
    expect(invoice.trialLastDay).toBe('2026-12-26')
    expect(invoice.dueOn).toBe('2026-12-27')
  })

  it('marks a free plan paid at once, which also ends any trial', () => {
    const invoice = estimateFirstInvoice(plan({ amount: 0, trialDays: 14 }), {}, today)

    expect(invoice.status).toBe('Active')
    expect(invoice.paidOnCreate).toBe(true)
    expect(invoice.trialLastDay).toBeNull()
    expect(invoice.dueOn).toBe('2026-12-13')
  })
})

describe('nextStart', () => {
  it('counts February as 30 days and a year with 29 February as 366', () => {
    expect(toDateOnly(nextStart(new Date(Date.UTC(2027, 1, 1)), 'Monthly'))).toBe('2027-03-03')
    expect(toDateOnly(nextStart(new Date(Date.UTC(2027, 5, 1)), 'Yearly'))).toBe('2028-06-01')
  })
})

describe('validateStep', () => {
  it('asks for the name, country, size and industry', () => {
    const form = emptyForm()

    expect(Object.keys(validateStep('organization', form))).toEqual(['org-name', 'org-country'])
    expect(Object.keys(validateStep('about', form))).toEqual(['org-size', 'org-industry'])
  })

  it('wants the street and city once any part of the address is given', () => {
    const form = { ...emptyForm(), name: 'Indus', countryCode: 'PK', address: { line1: '', line2: '', city: '', state: '', postalCode: '54000' } }

    expect(Object.keys(validateStep('organization', form))).toEqual(['org-address-line1', 'org-address-city'])
  })

  it('refuses an admin email and needs no names for an existing user', () => {
    const form = { ...emptyForm(), owner: { firstName: '', lastName: '', email: 'sara@indus.pk' } }

    expect(validateStep('owner', form, { status: 'Admin', ownedOrganizations: 0 })['owner-email']).toContain('admin')
    expect(validateStep('owner', form, { status: 'OrganizationUser', firstName: 'Sara', lastName: 'Khan', ownedOrganizations: 1 })).toEqual({})
  })
})

describe('validateStep extras', () => {
  const errorFor = (value: string) => validateStep('extras', { ...emptyForm(), extras: { users: value } }, null, plan())['extra-users']

  it('accepts an empty box and whole packs up to the maximum', () => {
    expect(errorFor('')).toBeUndefined()
    expect(errorFor('0')).toBeUndefined()
    expect(errorFor(' 20 ')).toBeUndefined()
  })

  it('refuses anything else, saying why', () => {
    expect(errorFor('abc')).toBe('Enter a whole number, such as 5, or leave it empty.')
    expect(errorFor('-5')).toBe('Enter a whole number, such as 5, or leave it empty.')
    expect(errorFor('2.5')).toBe('Enter a whole number, such as 5, or leave it empty.')
    expect(errorFor('25')).toBe('The plan allows up to 20 extra users.')
    expect(errorFor('7')).toBe('Buy in packs of 5: 5, 10, 15 and so on.')
  })
})

describe('toRequest', () => {
  it('sends the existing owner\'s names, only extras above zero, and no empty address', () => {
    const form = { ...emptyForm(), name: ' Indus ', countryCode: 'PK', planId: 'business', extras: { users: '5', other: '0' }, owner: { firstName: '', lastName: '', email: 'sara@indus.pk' } }

    const request = toRequest(form, plan(), { status: 'OrganizationUser', firstName: 'Sara', lastName: 'Khan', ownedOrganizations: 1 })

    expect(request.name).toBe('Indus')
    expect(request.address).toBeNull()
    expect(request.owner).toEqual({ firstName: 'Sara', lastName: 'Khan', email: 'sara@indus.pk' })
    expect(request.extras).toEqual([{ applicationFeatureId: 'users', quantity: 5 }])
  })
})
