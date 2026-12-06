import type { PermissionGroup } from '@/services/roles'
import { describe, expect, it } from 'vitest'
import { differences, groupState, groupSummary, ordered, selectAll, toggle, toggleGroup, waitsForParent } from './permissions'

function group(name: string, ...actions: string[]): PermissionGroup {
  const read = `read_${name.toLowerCase()}`
  return {
    groupName: name,
    permissions: ['Read', ...actions].map(short => ({
      name: short === 'Read' ? read : `${short.toLowerCase()}_${name.toLowerCase()}`,
      shortName: short,
      displayName: `${short} ${name}`,
      description: '',
      parentName: short === 'Read' ? undefined : read,
    })),
  }
}

const users = group('Users', 'Create', 'Update')
const plans = group('Plans', 'Create')
const entitlements = group('Entitlements')
const groups = [plans, users, entitlements]

describe('role permission picker', () => {
  it('ticks a child only once its parent is ticked', () => {
    expect(toggle(groups, [], 'create_users')).toEqual([])
    expect(waitsForParent(groups, [], 'create_users')).toBe(true)
    expect(toggle(groups, ['read_users'], 'create_users')).toEqual(['read_users', 'create_users'])
    expect(waitsForParent(groups, ['read_users'], 'create_users')).toBe(false)
  })

  it('unticking Read also unticks the page\'s other actions', () => {
    expect(toggle(groups, ['read_plans', 'read_users', 'create_users', 'update_users'], 'read_users')).toEqual(['read_plans'])
    expect(toggle(groups, ['read_users', 'create_users'], 'create_users')).toEqual(['read_users'])
  })

  it('ticks a whole page, and clears it when it is all ticked', () => {
    expect(toggleGroup(groups, ['read_plans'], users)).toEqual(['read_plans', 'read_users', 'create_users', 'update_users'])
    expect(toggleGroup(groups, ['read_plans', 'read_users', 'create_users', 'update_users'], users)).toEqual(['read_plans'])
  })

  it('keeps the list in page order and drops unknown names', () => {
    expect(ordered(groups, ['read_users', 'not_real', 'read_plans', 'read_plans'])).toEqual(['read_plans', 'read_users'])
    expect(selectAll(groups)).toHaveLength(6)
  })

  it('summarises each page', () => {
    expect(groupSummary(users, [])).toBe('No access')
    expect(groupSummary(users, ['read_users', 'update_users'])).toBe('Read, Update')
    expect(groupSummary(users, selectAll(groups))).toBe('Full access')
    expect(groupSummary(entitlements, ['read_entitlements'])).toBe('Read')
    expect(groupState(users, ['read_users'])).toBe('indeterminate')
    expect(groupState(users, [])).toBe(false)
  })

  it('counts the differences between two lists', () => {
    expect(differences(['a', 'b'], ['b', 'c', 'd'])).toBe(3)
    expect(differences(['a'], ['a'])).toBe(0)
  })
})
