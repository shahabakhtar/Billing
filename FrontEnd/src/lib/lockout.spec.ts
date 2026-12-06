import { describe, expect, it } from 'vitest'
import { ApiError } from '@/api/errors'
import { lockReasonOf, readLockedState } from './lockout'

describe('lockReasonOf', () => {
  it('reads the reason from a 423 AccountLocked error', () => {
    expect(lockReasonOf(new ApiError(423, 'Account locked', 'Locked', [{ key: 'LockedByAdmin' }]))).toBe('LockedByAdmin')
    expect(lockReasonOf(new ApiError(423, 'Account locked', 'Locked', [{ key: 'TooManyAttempts' }]))).toBe('TooManyAttempts')
  })

  it('treats an unknown reason on a 423 as too many attempts', () => {
    expect(lockReasonOf(new ApiError(423, 'Account locked', 'Locked'))).toBe('TooManyAttempts')
  })

  it('ignores every other failure', () => {
    expect(lockReasonOf(new ApiError(401, 'Unauthorized', 'Email or password didn\'t match.'))).toBeNull()
    expect(lockReasonOf(new Error('boom'))).toBeNull()
  })
})

describe('readLockedState', () => {
  it('keeps only valid values', () => {
    expect(readLockedState({ reason: 'LockedByAdmin', email: 'a@example.com', back: '/login' }))
      .toEqual({ reason: 'LockedByAdmin', email: 'a@example.com' })
    expect(readLockedState({ reason: 'Hacked', email: 42 })).toEqual({ reason: undefined, email: undefined })
    expect(readLockedState(null)).toEqual({ reason: undefined, email: undefined })
  })
})
