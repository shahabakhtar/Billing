import axios, { type AxiosInstance, type AxiosRequestConfig, isAxiosError } from 'axios'

/** One error as the Billing API returns it (`ErrorObject` on the server). */
export interface ApiErrorItem {
  title?: string
  message?: string
  type?: string
  showToast?: boolean
  key?: unknown
}

/** Every Billing API response is wrapped like this (`ApiResponseObject` on the server). */
export interface ApiEnvelope<T> {
  data: T
  success: boolean
  errors?: ApiErrorItem[]
}

/** Paged list result (`PaginatedResponse<T>` on the server). */
export interface PaginatedResponse<T> {
  items: T[]
  totalItems: number
  pageNumber: number
  pageSize: number
  totalPages: number
}

/** A failed API call, with the server's message ready to show to the user. */
export class ApiError extends Error {
  readonly status: number
  readonly title: string
  readonly errors: ApiErrorItem[]
  readonly showToast: boolean

  constructor(status: number, title: string, message: string, errors: ApiErrorItem[] = [], showToast = true) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.title = title
    this.errors = errors
    this.showToast = showToast
  }
}

export interface ApiClientOptions {
  /** Empty in development: requests go to the Vite dev server, which forwards /api to the .NET API. */
  baseURL?: string
  /** Returns the current bearer token, if any. */
  getToken?: () => string | null
  /** Called when the API answers 401 (missing, expired or revoked session). */
  onUnauthorized?: () => void
  /** Lets tests replace the network layer. */
  adapter?: AxiosRequestConfig['adapter']
}

const FALLBACK_MESSAGE = 'Something went wrong. Please try again.'

/** Turns any failure (HTTP error, network error, `success: false`) into an {@link ApiError}. */
export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError)
    return error

  if (isAxiosError(error)) {
    if (!error.response)
      return new ApiError(0, 'Network error', 'The server could not be reached. Check your connection.')

    return fromEnvelope(error.response.status, error.response.statusText, error.response.data)
  }

  return new ApiError(0, 'Unexpected error', error instanceof Error ? error.message : FALLBACK_MESSAGE)
}

function fromEnvelope(status: number, statusText: string | undefined, data: unknown): ApiError {
  const body = data as Partial<ApiEnvelope<unknown>> | undefined
  const errors = Array.isArray(body?.errors) ? body.errors : []
  const first = errors[0]
  return new ApiError(
    status,
    first?.title || statusText || 'Request failed',
    first?.message || FALLBACK_MESSAGE,
    errors,
    first?.showToast ?? true,
  )
}

/**
 * Wraps axios for the Billing API: adds the bearer token, unwraps `{ data, success, errors }`
 * so callers receive `data` directly, and throws {@link ApiError} for every failure.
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
      const response = await http.request<ApiEnvelope<T>>(config)
      const body = response.data
      if (body && typeof body === 'object' && 'success' in body) {
        if (!body.success)
          throw fromEnvelope(response.status, response.statusText, body)
        return body.data
      }
      return body as T
    }
    catch (error) {
      const apiError = toApiError(error)
      if (apiError.status === 401)
        options.onUnauthorized?.()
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
