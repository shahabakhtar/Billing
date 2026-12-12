import type { PlanPrice } from '@/services/plans'
import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import PlanPriceTable from './PlanPriceTable.vue'

function price(overrides: Partial<PlanPrice>): PlanPrice {
  return {
    id: 'p1',
    regionId: 'global',
    regionName: 'Global',
    gatewayId: 'stripe',
    gatewayName: 'Stripe',
    currency: 'USD',
    amount: 49,
    isActive: true,
    createdAt: '2026-12-03T00:00:00Z',
    isReplaced: false,
    extras: [{ applicationFeatureId: 'suite-users', applicationName: 'Suite', featureName: 'Users', amount: 4 }],
    ...overrides,
  }
}

const extraFeatures = [{ applicationFeatureId: 'suite-users', applicationName: 'Suite', featureName: 'Users', additionalQuantityStep: 5, maxAdditionalQuantity: 50 }]

function render(props: Record<string, unknown> = {}) {
  const prices = [price({}), price({ id: 'p2', gatewayId: 'cash', gatewayName: 'Cash', amount: 45, isActive: false, replacedPriceId: 'p0' })]
  return mount(PlanPriceTable, {
    props: {
      region: { name: 'Global', currency: 'USD', isDefault: true },
      prices,
      allPrices: [...prices, price({ id: 'p0', gatewayId: 'cash', gatewayName: 'Cash', amount: 40, isActive: false, isReplaced: true, deactivatedAt: '2026-12-01T00:00:00Z' })],
      missing: [{ id: 'polar', name: 'Polar' }],
      extraFeatures,
      interval: 'Monthly',
      published: true,
      editable: true,
      gatewayKinds: { stripe: 'Online', cash: 'Offline' },
      ...props,
    },
  })
}

describe('PlanPriceTable', () => {
  it('shows a column per gateway and a row for the plan price and each extra', () => {
    const view = render()
    const rows = view.findAll('[role="row"]')
    expect(rows).toHaveLength(4)
    const planRow = rows[1]!.findAll('[role="cell"]').map(cell => cell.text())
    expect(planRow).toEqual(['49.00', '45.00', '—'])
    const extraRow = rows[2]!.findAll('[role="cell"]').map(cell => cell.text())
    expect(extraRow).toEqual(['4.00', '4.00', '—'])
    expect(rows[2]!.find('[role="rowheader"]').text()).toContain('Suite, extra users')
  })

  it('counts active prices and notes what a changed price replaced', () => {
    const view = render()
    expect(view.text()).toContain('1 of 2 prices active, amounts in USD')
    expect(view.text()).toContain('Cash: earlier USD 40.00')
  })

  it('offers Add price for a gateway without one only when prices can be edited', () => {
    expect(render().find('[data-test="price-add-Global-Polar"]').exists()).toBe(true)
    const readOnly = render({ editable: false, missing: [] })
    expect(readOnly.find('[data-test="price-add-Global-Polar"]').exists()).toBe(false)
    expect(readOnly.find('[data-test="price-menu-Global-Stripe"]').exists()).toBe(false)
  })
})
