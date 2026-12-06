import { describe, expect, it } from 'vitest'
import { initials } from './text'

describe('initials', () => {
  it('takes the first letter of the first two words', () => {
    expect(initials('Ayesha', 'Raza')).toBe('AR')
    expect(initials('mei lin', 'Tan')).toBe('ML')
    expect(initials('Grace Mensah')).toBe('GM')
  })

  it('skips empty parts', () => {
    expect(initials('', 'Raza')).toBe('R')
    expect(initials(null, undefined, '  ')).toBe('')
  })

  it('lets callers chain a fallback', () => {
    expect(initials('', '') || initials('admin@billing.local')).toBe('A')
  })
})
