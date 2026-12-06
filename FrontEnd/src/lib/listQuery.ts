import type { LocationQuery, LocationQueryRaw } from 'vue-router'
import type { ListState } from '@/api/pagination'
import type { SortMode } from '@/api/types'
import { isEmptyFilter } from '@/api/pagination'

/**
 * How one list page reads its state from the URL. Keys in the URL: `q` (search), `sort`, `dir`, `page`, `size`,
 * and one key per filter. Keeping the state in the URL makes reload, back/forward and shared links show the
 * same list.
 */
export interface ListQueryConfig<TFilters extends Record<string, unknown>, TSort extends string> {
  defaults: ListState<TFilters, TSort>
  sorts: readonly TSort[]
  /** The direction a column starts in when first clicked; ascending unless given (e.g. dates newest first). */
  firstDir?: Partial<Record<TSort, SortMode>>
  pageSizes: readonly number[]
  /** Reads each filter from its URL value; return undefined for a value the list does not support. */
  filters: { [K in keyof TFilters]-?: (value: string) => TFilters[K] | undefined }
}

/** Separates the values of a filter with several values in the URL: `?status=Invited,Locked`. */
const LIST_SEPARATOR = ','

/** A filter parser for one value out of `allowed`. */
export function oneOf<V extends string>(allowed: readonly V[]) {
  return (value: string): V | undefined => allowed.find(option => option === value)
}

/**
 * A filter parser for several values out of `allowed`, written comma-separated in the URL. Unknown and repeated
 * values are dropped; nothing left means no filter. The result keeps the order of `allowed`, so the same choice
 * always gives the same URL.
 */
export function manyOf<V extends string>(allowed: readonly V[]) {
  return (value: string): V[] | undefined => {
    const picked = new Set(value.split(LIST_SEPARATOR).map(part => part.trim()))
    const values = allowed.filter(option => picked.has(option))
    return values.length ? values : undefined
  }
}

function first(value: LocationQuery[string] | undefined): string | undefined {
  const item = Array.isArray(value) ? value[0] : value
  return typeof item === 'string' ? item : undefined
}

function filterKeys<TFilters extends Record<string, unknown>>(filters: { [K in keyof TFilters]-?: unknown }) {
  return Object.keys(filters) as (keyof TFilters & string)[]
}

/** The list state in a URL; anything missing or unsupported falls back to the default. */
export function parseListQuery<TFilters extends Record<string, unknown>, TSort extends string>(
  query: LocationQuery,
  config: ListQueryConfig<TFilters, TSort>,
): ListState<TFilters, TSort> {
  const { defaults } = config
  const filters: Partial<TFilters> = {}
  for (const key of filterKeys<TFilters>(config.filters)) {
    const raw = first(query[key])
    const value = raw === undefined ? undefined : config.filters[key](raw)
    if (value !== undefined)
      filters[key] = value
  }

  const sort = config.sorts.find(option => option === first(query.sort))
  const dir = first(query.dir)
  const page = Number.parseInt(first(query.page) ?? '', 10)
  const size = Number.parseInt(first(query.size) ?? '', 10)
  return {
    search: first(query.q) ?? defaults.search,
    filters: { ...defaults.filters, ...filters },
    sort: sort ?? defaults.sort,
    dir: sort && (dir === 'asc' || dir === 'desc') ? dir : defaults.dir,
    page: Number.isFinite(page) && page > 0 ? page : 1,
    size: config.pageSizes.find(option => option === size) ?? defaults.size,
  }
}

/** The URL query for a list state; defaults are left out so the plain page has a clean URL. */
export function toListQuery<TFilters extends Record<string, unknown>, TSort extends string>(
  state: ListState<TFilters, TSort>,
  config: ListQueryConfig<TFilters, TSort>,
): LocationQueryRaw {
  const { defaults } = config
  const query: LocationQueryRaw = {}
  if (state.search.trim())
    query.q = state.search.trim()
  for (const key of filterKeys<TFilters>(config.filters)) {
    const value = state.filters[key]
    if (isEmptyFilter(value) || value === defaults.filters[key])
      continue
    query[key] = Array.isArray(value) ? value.join(LIST_SEPARATOR) : String(value)
  }
  if (state.sort !== defaults.sort || state.dir !== defaults.dir) {
    query.sort = state.sort
    query.dir = state.dir
  }
  if (state.page > 1)
    query.page = String(state.page)
  if (state.size !== defaults.size)
    query.size = String(state.size)
  return query
}

/** Clicking a column header: the same column flips direction; another column starts in its first direction. */
export function nextSort<TFilters extends Record<string, unknown>, TSort extends string>(
  state: ListState<TFilters, TSort>,
  column: TSort,
  config: ListQueryConfig<TFilters, TSort>,
): Pick<ListState<TFilters, TSort>, 'sort' | 'dir'> {
  if (state.sort === column)
    return { sort: column, dir: state.dir === 'asc' ? 'desc' : 'asc' }
  return { sort: column, dir: config.firstDir?.[column] ?? 'asc' }
}

/** True when the list is narrowed by a search or any filter. */
export function hasActiveFilters<TFilters extends Record<string, unknown>, TSort extends string>(
  state: ListState<TFilters, TSort>,
): boolean {
  return !!state.search.trim() || Object.values(state.filters).some(value => !isEmptyFilter(value))
}
