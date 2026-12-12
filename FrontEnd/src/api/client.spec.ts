import { AxiosError, AxiosHeaders, type AxiosAdapter, type InternalAxiosRequestConfig } from 'axios'
import { describe, expect, it, vi } from 'vitest'
import { createApiClient } from './client'
import { ApiError, toApiError, toastMessages } from './errors'

/** A fake network layer: answers every request with the given status and body, and records the request. */
function fakeAdapter(status: number, data: unknown) {
  const requests: InternalAxiosRequestConfig[] = []
  const adapter: AxiosAdapter = async (config) => {
    requests.push(config)
    const response = { data, status, statusText: `HTTP ${status}`, headers: {}, config }
    if (status >= 400)
      throw new AxiosError(`Request failed with status code ${status}`, 'ERR_BAD_RESPONSE', config, null, response)
    return response
  }
  return { adapter, requests }
}

function headerOf(config: InternalAxiosRequestConfig, name: string) {
  return AxiosHeaders.from(config.headers).get(name)
}

describe('createApiClient', () => {
  it('unwraps the data of a successful response', async () => {
    const { adapter } = fakeAdapter(200, { success: true, data: { id: 1, name: 'Plan' }, errors: [] })
    const client = createApiClient({ adapter })

    await expect(client.get('/api/plans/1')).resolves.toEqual({ id: 1, name: 'Plan' })
  })

  it('returns a body that is not wrapped as it is', async () => {
    const { adapter } = fakeAdapter(200, 'Healthy')
    const client = createApiClient({ adapter })

    await expect(client.get('/health')).resolves.toBe('Healthy')
  })

  it('sends the bearer token when there is one', async () => {
    const { adapter, requests } = fakeAdapter(200, { success: true, data: null })
    const client = createApiClient({ adapter, getToken: () => 'abc123' })

    await client.get('/api/me')

    expect(headerOf(requests[0]!, 'Authorization')).toBe('Bearer abc123')
  })

  it('sends no Authorization header without a token', async () => {
    const { adapter, requests } = fakeAdapter(200, { success: true, data: null })
    const client = createApiClient({ adapter, getToken: () => null })

    await client.get('/api/me')

    expect(headerOf(requests[0]!, 'Authorization')).toBeFalsy()
  })

  it('throws the server message for an error response', async () => {
    const { adapter } = fakeAdapter(400, {
      success: false,
      errors: [{ title: 'Validation failed', message: 'Email is required.', showToast: true }],
    })
    const client = createApiClient({ adapter })

    const error = await client.post('/api/admin/users', {}).catch(e => e)

    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({ status: 400, title: 'Validation failed', message: 'Email is required.' })
  })

  it('throws when a 200 response says success: false', async () => {
    const { adapter } = fakeAdapter(200, { success: false, errors: [{ title: 'Action Failed', message: 'Not allowed.' }] })
    const client = createApiClient({ adapter })

    await expect(client.get('/api/x')).rejects.toMatchObject({ status: 200, message: 'Not allowed.' })
  })

  it('calls onUnauthorized for a 401', async () => {
    const { adapter } = fakeAdapter(401, { success: false, errors: [{ title: '401 Unauthorized', message: 'Unauthorized User.' }] })
    const onUnauthorized = vi.fn()
    const client = createApiClient({ adapter, onUnauthorized })

    await expect(client.get('/api/me')).rejects.toMatchObject({ status: 401 })
    expect(onUnauthorized).toHaveBeenCalledOnce()
  })

  it('does not call onUnauthorized for a 403', async () => {
    const { adapter } = fakeAdapter(403, { success: false, errors: [{ title: '403 Forbidden', message: 'Permission denied' }] })
    const onUnauthorized = vi.fn()
    const client = createApiClient({ adapter, onUnauthorized })

    await expect(client.get('/api/admin/users/1')).rejects.toMatchObject({ status: 403, message: 'Permission denied' })
    expect(onUnauthorized).not.toHaveBeenCalled()
  })

  it('toasts the errors without a field that ask for it, and still rejects', async () => {
    const { adapter } = fakeAdapter(400, { success: false, errors: [
      { message: 'Plan not found', showToast: true },
      { message: 'A plan called Pro already exists.', showToast: true, key: 'Name' },
      { message: 'Shown by the page', showToast: false },
    ] })
    const onToast = vi.fn()
    const client = createApiClient({ adapter, onToast })

    await expect(client.put('/api/plans/1', {})).rejects.toBeInstanceOf(ApiError)
    expect(onToast.mock.calls).toEqual([['Plan not found']])
  })

  it('toasts nothing for a 401: the session-ended toast covers it', async () => {
    const { adapter } = fakeAdapter(401, { success: false, errors: [{ title: '401 Unauthorized', message: 'Unauthorized User.', showToast: true }] })
    const onToast = vi.fn()
    const client = createApiClient({ adapter, onToast })

    await expect(client.get('/api/me')).rejects.toMatchObject({ status: 401 })
    expect(onToast).not.toHaveBeenCalled()
  })
})

describe('toastMessages', () => {
  it('toasts a failure that came with no error list', () => {
    expect(toastMessages(toApiError(new AxiosError('Network Error', 'ERR_NETWORK')))).toEqual(['The server could not be reached. Check your connection.'])
  })

  it('treats an error that does not say as one to toast', () => {
    expect(toastMessages(new ApiError(404, 'Not Found', 'Gone', [{ message: 'Gone' }]))).toEqual(['Gone'])
  })
})

describe('toApiError', () => {
  it('reports a network failure in plain words', () => {
    const error = toApiError(new AxiosError('Network Error', 'ERR_NETWORK'))

    expect(error).toMatchObject({ status: 0, title: 'Network error' })
  })

  it('falls back to a generic message when the server sent none', () => {
    const config = { headers: new AxiosHeaders() } as InternalAxiosRequestConfig
    const error = toApiError(new AxiosError('boom', 'ERR_BAD_RESPONSE', config, null,
      { data: '<html>Bad Gateway</html>', status: 502, statusText: 'Bad Gateway', headers: {}, config }))

    expect(error).toMatchObject({ status: 502, title: 'Bad Gateway', message: 'Something went wrong. Please try again.' })
  })
})
