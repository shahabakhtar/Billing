<script setup lang="ts">
import type { SortMode } from '@/api/types'
import { ArrowDown, ArrowUp, ArrowUpDown } from '@lucide/vue'
import { computed } from 'vue'

/** A table header cell that sorts its column when clicked and tells screen readers the current order. */
defineOptions({ inheritAttrs: false })

const props = defineProps<{
  label: string
  /** This column is the one the list is sorted by. */
  active: boolean
  dir: SortMode
  align?: 'left' | 'center' | 'right'
}>()

const emit = defineEmits<{ sort: [] }>()

const ariaSort = computed(() => (!props.active ? 'none' : props.dir === 'asc' ? 'ascending' : 'descending'))
const icon = computed(() => (!props.active ? ArrowUpDown : props.dir === 'asc' ? ArrowUp : ArrowDown))
</script>

<template>
  <th scope="col" :class="['px-4 py-2.5 font-medium', align === 'right' && 'text-right', align === 'center' && 'text-center']" :aria-sort="ariaSort">
    <button type="button" class="inline-flex items-center gap-1 hover:text-foreground" v-bind="$attrs" @click="emit('sort')">
      {{ label }}
      <component :is="icon" class="size-3.5" aria-hidden="true" />
    </button>
  </th>
</template>
