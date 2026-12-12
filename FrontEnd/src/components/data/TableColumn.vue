<script setup lang="ts" generic="T = any">
import type { SortMode } from '@/api/types'

// Declares one column of the DataTable or ListTable it sits in; the table reads these props and the slot.
// Renders nothing itself. Use `tableColumn<Row>()` from './columns' for a typed `row` in the slot.
defineProps<{
  /** The row property shown in the cell; dot paths such as `role.name` work. */
  field: string
  label: string
  /** `true` sorts by `field`; a string sorts by that key instead (e.g. `created`). */
  sortable?: boolean | string
  firstDir?: SortMode
  align?: 'left' | 'center' | 'right'
  /** A CSS width for the header, such as `8rem`. */
  width?: string
  /** Can be turned off in the Columns menu. */
  hideable?: boolean
  /** Hideable, and off until the admin turns it on. */
  hiddenByDefault?: boolean
  /** The header is read by screen readers but not shown. */
  srOnly?: boolean
  /** Extra classes for the body cells. */
  class?: string
}>()

defineSlots<{
  default?: (props: { row: T, value: unknown }) => unknown
}>()
</script>

<template>
  <template v-if="false" />
</template>
