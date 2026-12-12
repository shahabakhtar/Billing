import type { ListQueryConfig } from './listQuery'
import { describe, expect, it } from 'vitest'
import { DEFAULT_PAGE_SIZES, hasActiveFilters, listConfig, manyOf, nextSort, oneOf, parseListQuery, toListQuery } from './listQuery'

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

describe('filters with several values', () => {
  interface Many extends Record<string, unknown> { status: ('Open' | 'Late' | 'Closed')[] }
  const many: ListQueryConfig<Many, Sort> = {
    defaults: { search: '', filters: {}, sort: 'name', dir: 'asc', page: 1, size: 10 },
    sorts: ['name'],
    pageSizes: [10],
    filters: { status: manyOf(['Open', 'Late', 'Closed'] as const) },
  }

  it('reads a comma-separated list, dropping unknown and repeated values, in a fixed order', () => {
    expect(parseListQuery({ status: 'Closed,Bogus,Open,Closed' }, many).filters).toEqual({ status: ['Open', 'Closed'] })
  })

  it('treats a list of nothing it knows as no filter', () => {
    expect(parseListQuery({ status: 'Bogus,' }, many).filters).toEqual({})
  })

  it('writes the list back comma-separated and leaves an empty list out', () => {
    expect(toListQuery({ ...many.defaults, filters: { status: ['Open', 'Late'] } }, many)).toEqual({ status: 'Open,Late' })
    expect(toListQuery({ ...many.defaults, filters: { status: [] } }, many)).toEqual({})
  })

  it('counts an empty list as no filter', () => {
    expect(hasActiveFilters({ ...many.defaults, filters: { status: [] } })).toBe(false)
    expect(hasActiveFilters({ ...many.defaults, filters: { status: ['Late'] } })).toBe(true)
  })

  it('oneOf accepts only the allowed values', () => {
    const parse = oneOf(['Open', 'Closed'] as const)
    expect(parse('Open')).toBe('Open')
    expect(parse('open')).toBeUndefined()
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

describe('listConfig', () => {
  const filters = [
    { key: 'status', label: 'Status', options: [{ value: 'Draft', label: 'Draft' }, { value: 'Published', label: 'Published' }], multiple: true },
    { key: 'kind', label: 'Kind', options: [{ value: 'A', label: 'A' }] },
  ]

  it('fills in the usual defaults', () => {
    const config = listConfig({ sorts: [{ key: 'name' }], defaultSort: 'created' })
    expect(config.defaults).toEqual({ search: '', filters: {}, sort: 'created', dir: 'asc', page: 1, size: 10 })
    expect(config.pageSizes).toEqual(DEFAULT_PAGE_SIZES)
    expect(config.sorts).toEqual(['created', 'name'])
  })

  it('accepts only the sorts the columns offer and the values each filter lists', () => {
    const config = listConfig({ sorts: [{ key: 'name' }], defaultSort: 'name', filters })
    const state = parseListQuery({ sort: 'passwordHash', status: 'Draft,Banana', kind: 'B' }, config)
    expect(state.sort).toBe('name')
    expect(state.filters).toEqual({ status: ['Draft'] })
  })

  it('starts a column in the direction it asks for', () => {
    const config = listConfig({ sorts: [{ key: 'lastLogin', firstDir: 'desc' }], defaultSort: 'name' })
    expect(nextSort(parseListQuery({}, config), 'lastLogin', config)).toEqual({ sort: 'lastLogin', dir: 'desc' })
  })

  it('uses a remembered page size only when the list offers it', () => {
    expect(listConfig({ sorts: [], defaultSort: 'name', size: 25 }).defaults.size).toBe(25)
    expect(listConfig({ sorts: [], defaultSort: 'name', size: 30 }).defaults.size).toBe(10)
  })
})
