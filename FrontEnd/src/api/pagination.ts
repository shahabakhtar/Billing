import type { PaginationRequest, SortMode } from './types'

/**
 * What a paged list page shows: its search, filters, sort, page and page size. Lists keep this in the URL
 * (see `@/lib/listQuery`) and turn it into a {@link PaginationRequest} with {@link toPaginationRequest}.
 * `TSort` is the page's own sort keys ("name"); the request uses the API's column names.
 */
export interface ListState<TFilters extends Record<string, unknown>, TSort extends string> {
  search: string
  filters: Partial<TFilters>
  sort: TSort
  dir: SortMode
  page: number
  size: number
}

/** A filter that narrows nothing: unset, blank, or a list with no values. */
export function isEmptyFilter(value: unknown): boolean {
  return value === undefined || value === null || value === '' || (Array.isArray(value) && value.length === 0)
}

/**
 * Builds the body for a paged list endpoint. `sortColumns` maps the page's sort keys to API columns
 * (e.g. name → firstName). Empty search and empty filter values are left out; a filter with several values is
 * sent as a list (`"status": ["Invited", "Locked"]`).
 */
export function toPaginationRequest<
  TFilters extends Record<string, unknown>,
  TSort extends string,
  TSortBy extends string,
>(state: ListState<TFilters, TSort>, sortColumns: Record<TSort, TSortBy>): PaginationRequest<TFilters, TSortBy> {
  const filters = Object.fromEntries(
    Object.entries(state.filters).filter(([, value]) => !isEmptyFilter(value)),
  ) as Partial<TFilters>

  return {
    pageNumber: state.page,
    pageSize: state.size,
    searchTerm: state.search.trim() || undefined,
    filters: Object.keys(filters).length ? filters : undefined,
    sortBy: sortColumns[state.sort],
    sortMode: state.dir,
  }
}
