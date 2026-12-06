import { describe, expect, it } from 'vitest'
import { pageItems } from './pagination'

describe('pageItems', () => {
  it('lists every page when there are few', () => {
    expect(pageItems(1, 1)).toEqual([1])
    expect(pageItems(3, 7)).toEqual([1, 2, 3, 4, 5, 6, 7])
  })

  it('keeps the first, last and nearby pages with gaps between', () => {
    expect(pageItems(10, 20)).toEqual([1, 'gap', 9, 10, 11, 'gap', 20])
  })

  it('fills in the start and end so the row keeps its length', () => {
    expect(pageItems(1, 20)).toEqual([1, 2, 3, 4, 'gap', 20])
    expect(pageItems(20, 20)).toEqual([1, 'gap', 17, 18, 19, 20])
  })
})
