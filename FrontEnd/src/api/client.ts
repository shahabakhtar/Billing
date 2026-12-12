import type { APIResponse } from './types'
import axios, { type AxiosInstance, type AxiosRequestConfig } from 'axios'
import { errorFromResponse, toApiError, toastMessages } from './errors'

export interface ApiClientOptions {
  /** Empty in development: requests go to the Vite dev server, which forwards /api to the .NET API. */
  baseURL?: string
  /** Returns the current bearer token, if any. */
  getToken?: () => string | null
  /** Called when the API answers 401 (missing, expired or revoked session). */
  onUnauthorized?: () => void
  /** Shows one error as a toast. Called for each error {@link toastMessages} picks. */
  onToast?: (message: string) => void
  /** Lets tests replace the network layer. */
  adapter?: AxiosRequestConfig['adapter']
}

/**
 * Wraps axios for the Billing API: adds the bearer token, unwraps `{ data, success, errors }`
 * so callers receive `data` directly, and throws {@link ApiError} for every failure.
 * This is the only file that imports axios.
 */
export function createApiClient(options: ApiClientOptions = {}) {
  const http: AxiosInstance = axios.create({
    baseURL: options.baseURL ?? '',
    headers: { 'Content-Type': 'application/json' },
    adapter: options.adapter,
  })

  http.interceptors.request.use((config) => {
    const token = options.getToken?.()
    if (token)
      config.headers.set('Authorization', `Bearer ${token}`)
    return config
  })

  async function request<T>(config: AxiosRequestConfig): Promise<T> {
    try {
      const response = await http.request<APIResponse<T>>(config)
      const body = response.data
      if (body && typeof body === 'object' && 'success' in body) {
        if (!body.success)
          throw errorFromResponse(response.status, response.statusText, body)
        return body.data
      }
      return body as T
    }
    catch (error) {
      const apiError = toApiError(error)
      if (apiError.status === 401)
        options.onUnauthorized?.()
      for (const message of toastMessages(apiError))
        options.onToast?.(message)
      throw apiError
    }
  }

  return {
    get: <T>(url: string, config?: AxiosRequestConfig) => request<T>({ ...config, method: 'GET', url }),
    post: <T>(url: string, data?: unknown, config?: AxiosRequestConfig) => request<T>({ ...config, method: 'POST', url, data }),
    put: <T>(url: string, data?: unknown, config?: AxiosRequestConfig) => request<T>({ ...config, method: 'PUT', url, data }),
    patch: <T>(url: string, data?: unknown, config?: AxiosRequestConfig) => request<T>({ ...config, method: 'PATCH', url, data }),
    delete: <T>(url: string, config?: AxiosRequestConfig) => request<T>({ ...config, method: 'DELETE', url }),
  }
}

export type ApiClient = ReturnType<typeof createApiClient>
