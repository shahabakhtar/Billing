import { afterEach, describe, expect, it } from 'vitest'
import { ApiError } from '@/api/errors'
import { fieldErrors, focusFirstError, pageError } from './forms'

describe('focusFirstError', () => {
  afterEach(() => {
    document.body.innerHTML = ''
  })

  it('focuses the first invalid field inside the form only', async () => {
    document.body.innerHTML = `
      <input id="behind" aria-invalid="true">
      <form id="dialog">
        <input id="name">
        <input id="amount" aria-invalid="true">
        <input id="extra" aria-invalid="true">
      </form>`
    expect(await focusFirstError(document.getElementById('dialog'))).toBe(true)
    expect(document.activeElement?.id).toBe('amount')
  })

  it('hands focus from an invalid group to its first control', async () => {
    document.body.innerHTML = `
      <fieldset id="reason" aria-invalid="true">
        <legend>Reason</legend>
        <input id="first" type="radio" name="r">
        <input id="second" type="radio" name="r">
      </fieldset>`
    await focusFirstError()
    expect(document.activeElement?.id).toBe('first')
  })

  it('answers false when nothing is invalid', async () => {
    document.body.innerHTML = '<form id="f"><input id="name"></form>'
    expect(await focusFirstError(document.getElementById('f'))).toBe(false)
    expect(document.activeElement).toBe(document.body)
  })
})

describe('fieldErrors', () => {
  function refused(...keys: unknown[]) {
    return new ApiError(400, 'Validation Failed', 'first', keys.map((key, index) => ({ key, message: `message ${index}` })))
  }

  it('names each field the way the JSON does', () => {
    expect(fieldErrors(refused('Code', 'Lines[0].Amount', 'RowVersion', 'URL', 'IDs'))).toEqual({
      'code': 'message 0',
      'lines[0].amount': 'message 1',
      'rowVersion': 'message 2',
      'url': 'message 3',
      'iDs': 'message 4',
    })
  })

  it('keeps the first message of a field and skips errors without one', () => {
    expect(fieldErrors(refused('Name', 'Name', undefined, ''))).toEqual({ name: 'message 0' })
  })

  it('gives nothing for a failure that is not from the API', () => {
    expect(fieldErrors(new Error('offline'))).toEqual({})
  })
})

describe('pageError', () => {
  it('skips toasted errors and errors for fields the page shows', () => {
    const failure = new ApiError(400, 'Failed', 'first', [
      { message: 'Toasted', showToast: true },
      { message: 'On the field', showToast: false, key: 'Name' },
      { message: 'For the page', showToast: false },
    ])
    expect(pageError(failure, undefined, ['name'])).toBe('For the page')
  })

  it('gives the page a field error for a field it does not show, even one marked for a toast', () => {
    const failure = new ApiError(409, 'Failed', 'first', [{ message: 'Someone else changed this plan.', showToast: true, key: 'RowVersion' }])
    expect(pageError(failure)).toBe('Someone else changed this plan.')
    expect(pageError(failure, undefined, ['rowVersion'])).toBeNull()
  })

  it('gives nothing when every error was toasted or is on a shown field', () => {
    expect(pageError(new ApiError(400, 'Failed', 'x', [{ message: 'Taken', key: 'Code' }]), undefined, ['code'])).toBeNull()
    expect(pageError(new ApiError(404, 'Not Found', 'Gone', [{ message: 'Gone', showToast: true }]))).toBeNull()
    expect(pageError(new ApiError(0, 'Network error', 'Offline'))).toBeNull()
    expect(pageError(new ApiError(401, 'Unauthorized', 'Signed out', [{ message: 'Signed out', showToast: false }]))).toBeNull()
  })

  it('gives the fallback for a failure that is not from the API', () => {
    expect(pageError(new Error('bug'), 'Couldn\'t save the price.')).toBe('Couldn\'t save the price.')
  })
})
