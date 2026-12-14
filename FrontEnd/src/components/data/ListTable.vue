<script setup lang="ts" generic="T">
import type { VNode } from 'vue'
import type { DataColumn } from './columns'
import type { ListFilter } from './types'
import type { ListState } from '@/api/pagination'
import type { PaginatedResponse } from '@/api/types'
import { RefreshCw } from '@lucide/vue'
import { useLocalStorage } from '@vueuse/core'
import { computed, onMounted, ref, shallowRef, watch } from 'vue'
import DateRangePicker from '@/components/date/DateRangePicker.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { useListPage } from '@/composables/useListPage'
import { useTableStorage } from '@/composables/useTableStorage'
import { DEFAULT_PAGE_SIZES, listConfig } from '@/lib/listQuery'
import { valueAt } from './columns'
import ColumnsMenu from './ColumnsMenu.vue'
import DataPagination from './DataPagination.vue'
import DataTable from './DataTable.vue'
import FilterSelect from './FilterSelect.vue'
import MultiFilterSelect from './MultiFilterSelect.vue'
import SearchInput from './SearchInput.vue'
import SelectionBar from './SelectionBar.vue'

/**
 * A paged list in a Card: search, filters, Clear filters, the table, and pagination. Search, filters, sort and page
 * live in the URL; on every change the table calls `fetch` with them. Columns are `<TableColumn>` and
 * `<TableActions>` in the default slot.
 *
 *   <ListTable label="Plans" :noun="['plan', 'plans']" :fetch="listPlans" :filters="filters" default-sort="created" storage-key="plans">
 *     <TableColumn field="name" label="Plan" sortable />
 *     <TableActions v-slot="{ row }">…</TableActions>
 *   </ListTable>
 */
const props = withDefaults(defineProps<{
  /** What the list shows, for headings and screen readers ("Plans"). */
  label: string
  /** What a row is, singular and plural. */
  noun: [string, string]
  // eslint-disable-next-line ts/no-explicit-any -- each page's service takes its own filter and sort types
  fetch: (state: ListState<any, any>) => Promise<PaginatedResponse<T>>
  filters?: ListFilter[]
  /** The sort with nothing chosen; need not be a column. */
  defaultSort?: string
  searchPlaceholder?: string
  /** Names the table in local storage, for its page size and columns; without it nothing is remembered. */
  storageKey?: string
  pageSizes?: readonly number[]
  selectable?: boolean
  rowKey?: string
  rowLabel?: (row: T) => string
}>(), {
  filters: () => [],
  defaultSort: 'name',
  searchPlaceholder: 'Search',
  storageKey: undefined,
  pageSizes: () => DEFAULT_PAGE_SIZES,
  selectable: false,
  rowKey: 'id',
  rowLabel: undefined,
})

/** The keys of the selected rows, kept through paging, sorting, search and filters. */
const selected = defineModel<(string | number)[]>('selected', { default: () => [] })

defineSlots<{
  default?: () => VNode[]
  'mobile'?: (props: { row: T }) => unknown
  'empty'?: (props: { filtered: boolean, search: string, clearFilters: () => void }) => unknown
  'toolbar-end'?: () => unknown
  'bulk-actions'?: (props: { keys: (string | number)[], rows: T[] }) => unknown
}>()

const storageKeyFor = props.storageKey ? useTableStorage(props.storageKey) : null
const storedSize = storageKeyFor ? useLocalStorage(storageKeyFor('pageSize'), 0) : ref(0)

const table = ref<{ columns: DataColumn[], visibility: Record<string, boolean>, menu: { options: { key: string, label: string }[], defaults: Record<string, boolean>, fixed: string[] } } | null>(null)

const config = computed(() => listConfig({
  sorts: (table.value?.columns ?? []).filter(column => column.sort).map(column => ({ key: column.sort!, firstDir: column.firstDir })),
  defaultSort: props.defaultSort,
  filters: props.filters,
  pageSizes: props.pageSizes,
  size: storedSize.value || undefined,
}))

const list = useListPage<T>(() => config.value, state => props.fetch(state))
const { state, searchText, items, totalItems, totalPages, hasFilters, loading, loaded, error } = list

// The columns register while the table first renders, so the URL is read and the first page loaded after that.
onMounted(list.start)

function setSize(size: number) {
  if (storageKeyFor)
    storedSize.value = size
  list.update({ size })
}

function dayRange(value: unknown) {
  if (typeof value !== 'string') return null
  const [from = '', to = ''] = value.split('..')
  return { from, to }
}

// ── Selected rows, also from pages no longer on screen ──
const seen = shallowRef(new Map<string | number, T>())
watch(items, (rows) => {
  const next = new Map(seen.value)
  for (const row of rows) {
    const key = valueAt(row, props.rowKey)
    if (typeof key === 'string' || typeof key === 'number')
      next.set(key, row)
  }
  seen.value = next
})
const selectedRows = computed(() => selected.value.flatMap(key => (seen.value.has(key) ? [seen.value.get(key)!] : [])))

const columnsMenu = computed(() => table.value?.menu)
const columnsVisibility = computed({
  get: () => table.value?.visibility ?? {},
  set: (value) => {
    if (table.value)
      table.value.visibility = value
  },
})

defineExpose({ reload: list.reload, items })
</script>

<template>
  <Card :aria-label="`${label} list`">
    <SelectionBar
      v-if="selectable && selected.length"
      :count="selected.length"
      :noun="noun"
      @clear="selected = []"
    >
      <slot name="bulk-actions" :keys="selected" :rows="selectedRows" />
    </SelectionBar>
    <div v-else class="flex flex-wrap items-center justify-between gap-2 border-b border-line-soft px-4 py-3">
      <div class="flex flex-wrap items-center gap-2">
        <SearchInput v-model="searchText" :label="`Search ${label.toLowerCase()}`" :placeholder="searchPlaceholder" data-test="search" />
        <template v-for="filter in filters" :key="filter.key">
          <div v-if="filter.dateRange" :class="['shrink-0 [&>div]:h-9', state.filters[filter.key] ? 'w-[250px]' : 'w-[130px]']">
            <DateRangePicker
              :model-value="dayRange(state.filters[filter.key])"
              :placeholder="filter.label"
              :data-test="`${filter.key}-filter`"
              @update:model-value="value => list.setFilter(filter.key, value ? `${value.from}..${value.to}` : undefined)"
              @clear="list.setFilter(filter.key, undefined)"
            />
          </div>
          <MultiFilterSelect
            v-else-if="filter.multiple"
            :model-value="state.filters[filter.key] as string[] | undefined"
            :label="filter.label"
            :options="filter.options"
            :data-test="`${filter.key}-filter`"
            @update:model-value="value => list.setFilter(filter.key, value)"
          />
          <FilterSelect
            v-else
            :model-value="state.filters[filter.key] as string | undefined"
            :label="filter.label"
            :options="filter.options"
            :data-test="`${filter.key}-filter`"
            @update:model-value="value => list.setFilter(filter.key, value)"
          />
        </template>
        <button
          v-if="hasFilters"
          type="button"
          class="h-9 px-1.5 text-[13px] font-medium text-muted-foreground underline underline-offset-3 hover:text-foreground"
          data-test="clear-filters"
          @click="list.clearFilters"
        >
          {{ filters.length ? 'Clear filters' : 'Clear search' }}
        </button>
      </div>
      <div v-if="$slots['toolbar-end'] || columnsMenu?.options.length" class="flex items-center gap-2">
        <slot name="toolbar-end" />
        <ColumnsMenu v-if="columnsMenu?.options.length" v-model="columnsVisibility" v-bind="columnsMenu" />
      </div>
    </div>

    <AppAlert v-if="error" variant="danger" :title="`Couldn't load ${noun[1]}. ${error}`" class="m-4">
      <template #action>
        <Tooltip>
          <TooltipTrigger as-child>
            <Button variant="ghost" size="icon-xs" aria-label="Try again" data-test="retry" @click="list.reload">
              <RefreshCw />
            </Button>
          </TooltipTrigger>
          <TooltipContent>Try again</TooltipContent>
        </Tooltip>
      </template>
    </AppAlert>

    <DataTable
      ref="table"
      v-model:selected="selected"
      :label="label"
      :rows="items"
      :row-key="rowKey"
      :row-label="rowLabel"
      :loading="loading"
      :loaded="loaded"
      :sort="state.sort"
      :dir="state.dir"
      :selectable="selectable"
      :columns-key="storageKeyFor?.('columns')"
      @sort="list.sortBy"
    >
      <slot />
      <template v-if="$slots.mobile" #mobile="{ row }">
        <slot name="mobile" :row="row" />
      </template>
      <template #empty>
        <template v-if="!error">
          <slot name="empty" :filtered="hasFilters" :search="state.search" :clear-filters="list.clearFilters">
            <EmptyState v-if="hasFilters" :title="`No ${noun[0]} matches these filters`">
              <Button variant="outline" @click="list.clearFilters">
                {{ filters.length ? 'Clear filters' : 'Clear search' }}
              </Button>
            </EmptyState>
            <EmptyState v-else :title="`No ${noun[1]} yet`" />
          </slot>
        </template>
      </template>
    </DataTable>

    <DataPagination
      v-if="loaded && totalItems > 0"
      :page="state.page"
      :total-pages="totalPages"
      :total-items="totalItems"
      :page-count="items.length"
      :size="state.size"
      :sizes="pageSizes"
      :noun="noun"
      @update:page="page => list.update({ page })"
      @update:size="setSize"
    />
  </Card>
</template>
