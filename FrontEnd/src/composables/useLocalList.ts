import type { Ref } from 'vue'
import type { PaginatedResponse } from '@/api/types'
import { useDebounceFn } from '@vueuse/core'
import { ref, shallowRef, watch } from 'vue'
import { pageError } from '@/lib/forms'

const SEARCH_DELAY_MS = 300
const TRY_AGAIN = 'Please try again.'

/**
 * A paged list that lives inside a page, such as a tab: its search, filters and page are kept here, not in the
 * URL, so the page's own query (the open tab) is left alone. Any change except paging goes back to page 1, the
 * search waits for a pause in typing, and answers that arrive out of order are ignored.
 */
export function useLocalList<TItem, TQuery extends { page: number, search: string }, TResult extends PaginatedResponse<TItem>>(
  initial: TQuery,
  fetchPage: (query: TQuery) => Promise<TResult>,
) {
  const query = ref({ ...initial }) as Ref<TQuery>
  const result = shallowRef<TResult | null>(null)
  const loading = ref(true)
  const error = ref<string | null>(null)
  const searchText = ref(initial.search)
  let latest = 0

  async function load() {
    const ticket = ++latest
    loading.value = true
    error.value = null
    try {
      const page = await fetchPage(query.value)
      if (ticket !== latest) return
      result.value = page
    }
    catch (failure) {
      if (ticket !== latest) return
      error.value = pageError(failure, TRY_AGAIN) ?? TRY_AGAIN
    }
    finally {
      if (ticket === latest) loading.value = false
    }
  }

  function change(patch: Partial<TQuery>) {
    query.value = { ...query.value, ...patch, ...('page' in patch ? {} : { page: 1 }) }
    void load()
  }

  const applySearch = useDebounceFn((value: string) => {
    if (value.trim() !== query.value.search.trim()) change({ search: value.trim() } as Partial<TQuery>)
  }, SEARCH_DELAY_MS)
  watch(searchText, value => applySearch(value))

  function reset() {
    searchText.value = ''
    query.value = { ...initial, size: (query.value as { size?: number }).size ?? (initial as { size?: number }).size } as TQuery
    void load()
  }

  return { query, result, loading, error, searchText, change, reset, reload: load, start: load }
}
