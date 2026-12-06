import { describe, expect, it } from 'vitest'
import { toPaginationRequest } from './pagination'

const sortColumns = { name: 'firstName', created: 'createdAt' } as const

describe('toPaginationRequest', () => {
  it('maps a list state onto the API pagination request', () => {
    const state = { search: ' raza ', filters: { status: 'Locked' }, sort: 'created' as const, dir: 'desc' as const, page: 2, size: 25 }

    expect(toPaginationRequest(state, sortColumns)).toEqual({
      pageNumber: 2,
      pageSize: 25,
      searchTerm: 'raza',
      filters: { status: 'Locked' },
      sortBy: 'createdAt',
      sortMode: 'desc',
    })
  })

  it('leaves out an empty search and empty filter values', () => {
    const state = { search: '  ', filters: { status: undefined, region: '' }, sort: 'name' as const, dir: 'asc' as const, page: 1, size: 10 }

    expect(toPaginationRequest(state, sortColumns)).toEqual({
      pageNumber: 1,
      pageSize: 10,
      searchTerm: undefined,
      filters: undefined,
      sortBy: 'firstName',
      sortMode: 'asc',
    })
  })

  it('sends a filter with several values as a list, and leaves an empty list out', () => {
    const state = { search: '', filters: { status: ['Invited', 'Locked'], region: [] }, sort: 'name' as const, dir: 'asc' as const, page: 1, size: 10 }

    expect(toPaginationRequest(state, sortColumns).filters).toEqual({ status: ['Invited', 'Locked'] })
  })
})
