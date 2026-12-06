/** One error as the Billing API returns it (`ErrorObject` on the server). */
export interface ApiErrorItem {
  title?: string
  message?: string
  type?: string
  showToast?: boolean
  key?: unknown
}

/** Wire shape of every Billing API response (`ApiResponseObject` on the server). Callers receive `data`, not this wrapper. */
export interface APIResponse<T> {
  data: T
  success: boolean
  errors?: ApiErrorItem[]
}

export type SortMode = 'asc' | 'desc'

/**
 * Body of every paged list endpoint (`PaginationRequest` on the server). Each list narrows `TFilters` to the
 * filters it supports and `TSortBy` to the columns it can sort on; the server ignores anything else.
 */
export interface PaginationRequest<
  TFilters extends Record<string, unknown> = Record<string, unknown>,
  TSortBy extends string = string,
> {
  pageNumber: number
  pageSize: number
  searchTerm?: string
  filters?: Partial<TFilters>
  /** Columns to search; most lists choose these on the server and ignore this. */
  searchProps?: string[]
  sortBy?: TSortBy
  sortMode?: SortMode
}

/** Paged list result (`PaginatedResponse<T>` on the server). */
export interface PaginatedResponse<T> {
  items: T[]
  totalItems: number
  pageNumber: number
  pageSize: number
  totalPages: number
}
