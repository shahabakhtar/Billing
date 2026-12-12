<script setup lang="ts" generic="T = any">
// The row actions column: always the last column, right-aligned, header for screen readers only, never sortable
// or hideable. Renders nothing itself; the table reads the slot.
defineProps<{
  /** The header screen readers hear; "Actions" unless given. */
  label?: string
  width?: string
  class?: string
}>()

defineSlots<{
  default?: (props: { row: T }) => unknown
}>()
</script>

<template>
  <template v-if="false" />
</template>
