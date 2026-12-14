import { describe, expect, it } from 'vitest'
import { Permissions } from '@/lib/permissions'
import { visibleNavigation } from './navigation'

const labels = (can: (p: string) => boolean) =>
  visibleNavigation(can).flatMap(group => group.items.map(item => item.label))

describe('visibleNavigation', () => {
  it('shows every item to an admin with every permission', () => {
    const all = labels(() => true)
    expect(all).toContain('Admin users')
    expect(all).toContain('Invoices')
    expect(all).toContain('Regions')
    expect(all).toContain('Gateways')
    expect(all).toContain('Applications')
    expect(all).toContain('Company profile')
    expect(all).toHaveLength(12)
  })

  it('hides items the role has no permission for', () => {
    const shown = labels(p => p === Permissions.InvoicesRead)
    expect(shown).toContain('Invoices')
    expect(shown).not.toContain('Admin users')
    expect(shown).not.toContain('Plans')
    expect(shown).not.toContain('Regions')
    expect(shown).not.toContain('Gateways')
    expect(shown).not.toContain('Applications')
  })

  it('drops a group when none of its items are visible', () => {
    const groups = visibleNavigation(() => false).map(group => group.title)
    expect(groups).not.toContain('Administration')
    expect(groups).not.toContain('Customers')
    expect(groups).not.toContain('Settings')
    expect(groups).toContain('Money')
  })
})
