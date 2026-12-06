import type { Permission, PermissionGroup } from '@/services/roles'

function allNames(groups: PermissionGroup[]) {
  const names: string[] = []
  for (const group of groups) {
    for (const permission of group.permissions)
      names.push(permission.name)
  }
  return names
}

function findPermission(groups: PermissionGroup[], name: string): Permission | undefined {
  for (const group of groups) {
    for (const permission of group.permissions) {
      if (permission.name === name)
        return permission
    }
  }
}

/** The ticked names in the order the groups list them, without unknown names or repeats. */
export function ordered(groups: PermissionGroup[], ticked: Iterable<string>): string[] {
  const chosen = new Set(ticked)
  const result: string[] = []
  for (const name of allNames(groups)) {
    if (chosen.has(name))
      result.push(name)
  }
  return result
}

/**
 * Ticks or unticks one permission. A child can only be ticked once its parent is; unticking a parent (a page's
 * Read) also unticks the page's other actions, so the result never holds a child without its parent.
 */
export function toggle(groups: PermissionGroup[], ticked: string[], name: string): string[] {
  const permission = findPermission(groups, name)
  if (!permission)
    return ticked

  if (ticked.includes(name)) {
    const remove = new Set([name])
    if (!permission.parentName) {
      for (const group of groups) {
        for (const item of group.permissions) {
          if (item.parentName === name)
            remove.add(item.name)
        }
      }
    }
    return ticked.filter(item => !remove.has(item))
  }

  if (permission.parentName && !ticked.includes(permission.parentName))
    return ticked

  return ordered(groups, [...ticked, name])
}

/** The page's checkbox: ticks the whole page, or clears it when it is all ticked already. */
export function toggleGroup(groups: PermissionGroup[], ticked: string[], group: PermissionGroup): string[] {
  const names = group.permissions.map(permission => permission.name)
  const allOn = names.every(name => ticked.includes(name))
  if (allOn) {
    const page = new Set(names)
    return ticked.filter(name => !page.has(name))
  }
  return ordered(groups, [...ticked, ...names])
}

export function selectAll(groups: PermissionGroup[]): string[] {
  return allNames(groups)
}

export type GroupState = boolean | 'indeterminate'

export function groupState(group: PermissionGroup, ticked: string[]): GroupState {
  let count = 0
  for (const permission of group.permissions) {
    if (ticked.includes(permission.name))
      count++
  }
  if (count === 0)
    return false
  if (count === group.permissions.length)
    return true
  return 'indeterminate'
}

/** "No access", "Read", "Full access", or the ticked actions: "Read, Create". */
export function groupSummary(group: PermissionGroup, ticked: string[]): string {
  const on = group.permissions.filter(permission => ticked.includes(permission.name))
  if (on.length === 0)
    return 'No access'
  if (on.length === group.permissions.length)
    return on.length === 1 ? 'Read' : 'Full access'
  return on.map(permission => permission.shortName).join(', ')
}

/** Whether `name` is waiting for its parent to be ticked first. */
export function waitsForParent(groups: PermissionGroup[], ticked: string[], name: string): boolean {
  const parent = findPermission(groups, name)?.parentName
  return !!parent && !ticked.includes(parent)
}

/** How many permissions differ between two lists. */
export function differences(a: string[], b: string[]): number {
  const left = new Set(a)
  const right = new Set(b)
  let count = 0
  for (const name of left) {
    if (!right.has(name))
      count++
  }
  for (const name of right) {
    if (!left.has(name))
      count++
  }
  return count
}
