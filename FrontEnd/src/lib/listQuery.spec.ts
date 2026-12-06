import type { ListQueryConfig } from './listQuery'
import { describe, expect, it } from 'vitest'
import { hasActiveFilters, nextSort, parseListQuery, toListQuery } from './listQuery'

interface Filters extends Record<string, unknown> {
  status: 'Open' | 'Closed'
  region: string
}
type Sort = 'name' | 'created'

const config: ListQueryConfig<Filters, Sort> = {
  defaults: { search: '', filters: {}, sort: 'name', dir: 'asc', page: 1, size: 10 },
  sorts: ['name', 'created'],
  firstDir: { created: 'desc' },
  pageSizes: [10, 25, 50],
  filters: {
    status: value => (value === 'Open' || value === 'Closed' ? value : undefined),
    region: value => value || undefined,
  },
}

describe('parseListQuery', () => {
  it('uses the defaults for a plain URL', () => {
    expect(parseListQuery({}, config)).toEqual(config.defaults)
  })

  it('reads search, filters, sort and page from the URL', () => {
    expect(parseListQuery({ q: 'acme', status: 'Open', region: 'EU', sort: 'created', dir: 'desc', page: '3', size: '25' }, config))
      .toEqual({ search: 'acme', filters: { status: 'Open', region: 'EU' }, sort: 'created', dir: 'desc', page: 3, size: 25 })
  })

  it('ignores values the list does not support', () => {
    expect(parseListQuery({ status: 'Deleted', sort: 'passwordHash', dir: 'up', page: '-2', size: '1000' }, config))
      .toEqual(config.defaults)
  })

  it('takes the first value when a key is repeated', () => {
    expect(parseListQuery({ status: ['Closed', 'Open'] }, config).filters).toEqual({ status: 'Closed' })
  })
})

describe('toListQuery', () => {
  it('leaves defaults out of the URL', () => {
    expect(toListQuery(config.defaults, config)).toEqual({})
  })

  it('round-trips a full state', () => {
    const state = { search: 'acme', filters: { status: 'Closed' as const, region: 'APAC' }, sort: 'created' as const, dir: 'desc' as const, page: 2, size: 50 }
    expect(parseListQuery(toListQuery(state, config) as Record<string, string>, config)).toEqual(state)
  })
})

describe('nextSort', () => {
  it('flips the direction of the current column', () => {
    expect(nextSort(config.defaults, 'name', config)).toEqual({ sort: 'name', dir: 'desc' })
  })

  it('starts a new column in its first direction', () => {
    expect(nextSort(config.defaults, 'created', config)).toEqual({ sort: 'created', dir: 'desc' })
  })
})

describe('hasActiveFilters', () => {
  it('is true for a search or any filter value', () => {
    expect(hasActiveFilters(config.defaults)).toBe(false)
    expect(hasActiveFilters({ ...config.defaults, search: 'x' })).toBe(true)
    expect(hasActiveFilters({ ...config.defaults, filters: { status: 'Open' } })).toBe(true)
    expect(hasActiveFilters({ ...config.defaults, filters: { status: undefined } })).toBe(false)
  })
})
