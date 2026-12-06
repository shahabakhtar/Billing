import type { ListState } from '@/api/pagination'
import type { PaginatedResponse } from '@/api/types'
import type { ListQueryConfig } from '@/lib/listQuery'
import { useDebounceFn } from '@vueuse/core'
import { computed, ref, shallowRef, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiError } from '@/api/errors'
import { hasActiveFilters, nextSort, parseListQuery, toListQuery } from '@/lib/listQuery'

const SEARCH_DELAY_MS = 300

/**
 * Everything a paged list page does besides drawing it: keeps search, filters, sort and page in the URL,
 * loads the page whenever they change (ignoring answers that arrive out of order), debounces the search box,
 * and moves back to the last page when a link points past it.
 *
 *   const list = useListPage(adminUserListQuery, listAdminUsers)
 */
export function useListPage<TItem, TFilters extends Record<string, unknown>, TSort extends string>(
  config: ListQueryConfig<TFilters, TSort>,
  fetchPage: (state: ListState<TFilters, TSort>) => Promise<PaginatedResponse<TItem>>,
) {
  const route = useRoute()
  const router = useRouter()

  // ── State in the URL ──
  const state = computed(() => parseListQuery(route.query, config))

  /** Changes the list; any change except paging itself goes back to page 1. */
  function update(change: Partial<ListState<TFilters, TSort>>) {
    const next = { ...state.value, ...change }
    if (!('page' in change))
      next.page = 1
    return router.replace({ query: toListQuery(next, config) })
  }

  function setFilter<K extends keyof TFilters>(key: K, value: TFilters[K] | undefined) {
    return update({ filters: { ...state.value.filters, [key]: value } })
  }

  function sortBy(column: TSort) {
    return update(nextSort(state.value, column, config))
  }

  /** Whether `column` is the sorted one, and in which direction; for SortableHeader. */
  function sortOf(column: TSort) {
    return { active: state.value.sort === column, dir: state.value.dir }
  }

  // ── Search box (debounced into the URL) ──
  const searchText = ref(state.value.search)
  const applySearch = useDebounceFn((value: string) => update({ search: value }), SEARCH_DELAY_MS)
  watch(searchText, value => applySearch(value))
  // Back/forward or "Clear filters" change the URL; keep the box in step.
  watch(() => state.value.search, (value) => {
    if (value !== searchText.value.trim())
      searchText.value = value
  })

  const hasFilters = computed(() => hasActiveFilters(state.value))

  function clearFilters() {
    searchText.value = ''
    return update({ search: '', filters: {} })
  }

  // ── Selection (for DataTable's checkboxes) ──
  /** Keys of the selected rows. Covers the page on screen only, so it clears whenever the list changes. */
  const selected = ref<(string | number)[]>([])
  watch(() => JSON.stringify(state.value), () => {
    selected.value = []
  })

  // ── Loading ──
  const items = shallowRef<TItem[]>([])
  const totalItems = ref(0)
  const totalPages = ref(1)
  const loading = ref(true)
  /** True once the first page has arrived; later loads keep the old rows on screen. */
  const loaded = ref(false)
  const error = ref<string | null>(null)
  let latest = 0

  async function load() {
    const request = state.value
    const ticket = ++latest
    loading.value = true
    error.value = null
    try {
      const page = await fetchPage(request)
      if (ticket !== latest)
        return
      items.value = page.items
      // After a reload (e.g. a bulk action), keep only the rows that are still there.
      const present = new Set(page.items.map(item => (item as { id?: string | number }).id))
      selected.value = selected.value.filter(key => present.has(key))
      totalItems.value = page.totalItems
      totalPages.value = Math.max(1, page.totalPages)
      loaded.value = true
      if (page.totalItems > 0 && request.page > page.totalPages)
        await update({ page: page.totalPages })
    }
    catch (failure) {
      if (ticket !== latest)
        return
      error.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
    }
    finally {
      if (ticket === latest)
        loading.value = false
    }
  }

  watch(() => JSON.stringify(state.value), load, { immediate: true })

  return {
    state,
    update,
    setFilter,
    sortBy,
    sortOf,
    searchText,
    hasFilters,
    clearFilters,
    selected,
    items,
    totalItems,
    totalPages,
    loading,
    loaded,
    error,
    reload: load,
  }
}
