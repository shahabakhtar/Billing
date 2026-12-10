<script setup lang="ts" generic="T, S extends string = string">
import type { DataColumn } from './columns'
import type { SortMode } from '@/api/types'
import { Check, Minus } from '@lucide/vue'
import { computed } from 'vue'
import { Checkbox } from '@/components/ui/checkbox'
import SortableHeader from './SortableHeader.vue'

/**
 * The list table every page uses: header (sortable where a column has `sort`), loading placeholders, rows, an
 * optional checkbox column, and an optional phone layout. Cells show the row field named by the column's key
 * unless the page fills the `#cell-<key>` slot. Put it inside a Card, under the toolbar and above DataPagination.
 *
 *   <DataTable label="Admin users" :columns="columns" :rows="rows" :loading :loaded :sort="state.sort" :dir="state.dir"
 *              selectable v-model:selected="list.selected.value" :row-label="row => row.name" @sort="list.sortBy">
 *     <template #cell-name="{ row }"><UserIdentity … /></template>
 *     <template #mobile="{ row }">…</template>
 *     <template #empty><EmptyState title="Nothing yet" /></template>
 *   </DataTable>
 */
const props = withDefaults(defineProps<{
  /** What the table lists, for screen readers. */
  label: string
  /** The visible columns, in order (see useTableColumns). */
  columns: DataColumn<S>[]
  rows: T[]
  /** The row field that identifies a row; selection holds these values. */
  rowKey?: keyof T
  loading?: boolean
  /** True once the first page has arrived; later loads dim the old rows instead of showing placeholders. */
  loaded?: boolean
  sort?: S
  dir?: SortMode
  /** Placeholder rows while the first page loads. */
  skeletonRows?: number
  /** Adds a checkbox to each row and a select-all checkbox for the page. */
  selectable?: boolean
  /** Names a row for its checkbox ("Select Ayesha Raza"). */
  rowLabel?: (row: T) => string
}>(), {
  rowKey: 'id' as never,
  loading: false,
  loaded: true,
  sort: undefined,
  dir: 'asc',
  skeletonRows: 5,
  selectable: false,
  rowLabel: undefined,
})

const emit = defineEmits<{ sort: [sort: S] }>()

/** The keys of the selected rows. */
const selected = defineModel<(string | number)[]>('selected', { default: () => [] })

defineSlots<{
  [cell: `cell-${string}`]: (props: { row: T, value: unknown }) => unknown
  mobile?: (props: { row: T }) => unknown
  empty?: () => unknown
}>()

const firstLoad = computed(() => props.loading && !props.loaded)
const reloading = computed(() => props.loading && props.loaded)
const empty = computed(() => props.loaded && !props.loading && props.rows.length === 0)

function valueOf(row: T, column: DataColumn<S>) {
  return (row as Record<string, unknown>)[column.key]
}
function keyOf(row: T, index: number): string | number {
  const key = row[props.rowKey as keyof T]
  return typeof key === 'string' || typeof key === 'number' ? key : index
}

// ── Selection ──
const rowKeys = computed(() => props.rows.map(keyOf))
const pickedOnPage = computed(() => rowKeys.value.filter(key => selected.value.includes(key)).length)
const allState = computed<boolean | 'indeterminate'>(() => {
  if (pickedOnPage.value === 0)
    return false
  return pickedOnPage.value === rowKeys.value.length ? true : 'indeterminate'
})

function isPicked(row: T, index: number) {
  return selected.value.includes(keyOf(row, index))
}
function pick(row: T, index: number, on: boolean | 'indeterminate') {
  const key = keyOf(row, index)
  selected.value = on === true
    ? [...selected.value.filter(item => item !== key), key]
    : selected.value.filter(item => item !== key)
}
function pickAll() {
  // Ticking the header with some or none picked selects the page; with all picked it clears the page.
  selected.value = allState.value === true
    ? selected.value.filter(key => !rowKeys.value.includes(key))
    : [...new Set([...selected.value, ...rowKeys.value])]
}
function labelFor(row: T, index: number) {
  return `Select ${props.rowLabel?.(row) ?? `row ${index + 1}`}`
}

const checkboxClass = 'data-[state=indeterminate]:border-primary data-[state=indeterminate]:bg-primary data-[state=indeterminate]:text-primary-foreground'
</script>

<template>
  <div :class="['relative overflow-x-auto', $slots.mobile && 'hidden md:block']" :aria-busy="loading">
    <table :aria-label="label" :class="['w-full text-sm tabular', reloading && 'opacity-60 transition-opacity']">
      <thead>
        <tr class="border-b text-left text-[13px] text-muted-foreground">
          <th v-if="selectable" scope="col" class="w-11 py-2.5 pr-0 pl-4">
            <Checkbox
              :model-value="allState"
              :disabled="!rows.length || firstLoad"
              :aria-label="`Select all ${label.toLowerCase()} on this page`"
              :class="checkboxClass"
              data-test="select-all"
              @update:model-value="pickAll"
            >
              <Minus v-if="allState === 'indeterminate'" />
              <Check v-else />
            </Checkbox>
          </th>
          <template v-for="column in columns" :key="column.key">
            <SortableHeader
              v-if="column.sort"
              :label="column.label"
              :active="sort === column.sort"
              :dir="dir"
              :align="column.align"
              :data-test="`sort-${column.key}`"
              @sort="emit('sort', column.sort!)"
            />
            <th v-else scope="col" :class="['px-4 py-2.5 font-medium', column.align === 'right' && 'text-right']">
              <span :class="column.srOnly && 'sr-only'">{{ column.label }}</span>
            </th>
          </template>
        </tr>
      </thead>
      <tbody v-if="firstLoad">
        <tr v-for="index in skeletonRows" :key="index" class="border-b border-line-soft last:border-0">
          <td v-if="selectable" class="py-3.5 pr-0 pl-4">
            <span class="block size-4 animate-pulse rounded-[4px] bg-muted" />
          </td>
          <td v-for="(column, position) in columns" :key="column.key" class="px-4 py-3.5">
            <span :class="['block h-3.5 animate-pulse rounded bg-muted', position === 0 ? 'w-48' : 'w-20', column.align === 'right' && 'ml-auto']" />
          </td>
        </tr>
      </tbody>
      <tbody v-else>
        <tr
          v-for="(row, index) in rows"
          :key="keyOf(row, index)"
          :class="['border-b border-line-soft last:border-0', isPicked(row, index) ? 'bg-muted' : 'hover:bg-accent']"
          :data-selected="isPicked(row, index) || undefined"
          data-test="row"
        >
          <td v-if="selectable" class="py-3 pr-0 pl-4">
            <Checkbox
              :model-value="isPicked(row, index)"
              :aria-label="labelFor(row, index)"
              data-test="select-row"
              @update:model-value="(on: boolean | 'indeterminate') => pick(row, index, on)"
            />
          </td>
          <td
            v-for="column in columns"
            :key="column.key"
            :class="['px-4 py-3', column.align === 'right' && 'text-right', column.class]"
          >
            <slot :name="`cell-${column.key}`" :row="row" :value="valueOf(row, column)">
              {{ valueOf(row, column) ?? '' }}
            </slot>
          </td>
        </tr>
      </tbody>
    </table>
  </div>

  <ul v-if="$slots.mobile" class="md:hidden" :aria-label="label" :aria-busy="loading">
    <template v-if="firstLoad">
      <li v-for="index in skeletonRows" :key="index" class="flex flex-col gap-2 border-b border-line-soft px-4 py-3.5 last:border-0">
        <span class="h-3.5 w-48 animate-pulse rounded bg-muted" />
        <span class="h-3 w-32 animate-pulse rounded bg-muted" />
      </li>
    </template>
    <template v-else>
      <li
        v-for="(row, index) in rows"
        :key="keyOf(row, index)"
        :class="[
          'flex items-start gap-1 border-b border-line-soft px-4 py-3.5 last:border-0',
          isPicked(row, index) && 'bg-muted',
          reloading && 'opacity-60',
        ]"
      >
        <!-- A 44px tap target around the checkbox. -->
        <label v-if="selectable" class="-my-2.5 -ml-3 flex size-11 shrink-0 items-center justify-center">
          <Checkbox
            :model-value="isPicked(row, index)"
            :aria-label="labelFor(row, index)"
            @update:model-value="(on: boolean | 'indeterminate') => pick(row, index, on)"
          />
        </label>
        <div class="min-w-0 flex-1">
          <slot name="mobile" :row="row" />
        </div>
      </li>
    </template>
  </ul>

  <slot v-if="empty" name="empty" />
</template>
