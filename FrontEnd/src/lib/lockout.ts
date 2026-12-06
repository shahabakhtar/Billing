import { ApiError } from '@/api/errors'

/** Why an account is locked, as the API reports it in the `key` of a 423 `AccountLocked` error. */
export type LockReason = 'TooManyAttempts' | 'LockedByAdmin'

/** What the sign-in page hands to the Account locked screen (kept in history state, never in the URL). */
export interface LockedState {
  reason: LockReason
  email: string
}

/** The lock reason when sign-in was refused because the account is locked; otherwise null. */
export function lockReasonOf(error: unknown): LockReason | null {
  if (!(error instanceof ApiError) || error.status !== 423)
    return null
  return error.errors[0]?.key === 'LockedByAdmin' ? 'LockedByAdmin' : 'TooManyAttempts'
}

/** Reads the hand-over from history state; anything missing or malformed falls back to a general message. */
export function readLockedState(state: unknown): Partial<LockedState> {
  const value = (state ?? {}) as Record<string, unknown>
  return {
    reason: value.reason === 'LockedByAdmin' || value.reason === 'TooManyAttempts' ? value.reason : undefined,
    email: typeof value.email === 'string' ? value.email : undefined,
  }
}
