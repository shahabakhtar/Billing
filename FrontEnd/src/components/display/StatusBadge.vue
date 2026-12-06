<script setup lang="ts">
import type { StatusTone } from './status'
import StatusDot from './StatusDot.vue'

/**
 * A soft status pill for the header of one record (an invoice, an admin). Lists and tables use StatusDot instead.
 *
 *   <StatusBadge tone="danger">Overdue</StatusBadge>
 */
withDefaults(defineProps<{ tone?: StatusTone }>(), { tone: 'neutral' })
</script>

<template>
  <span
    :class="[
      'inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs leading-5 font-medium whitespace-nowrap',
      tone === 'success' && 'bg-success-soft text-success-fg',
      tone === 'info' && 'bg-info-soft text-info-fg',
      tone === 'warning' && 'bg-warning-soft text-warning-fg',
      tone === 'danger' && 'bg-danger-soft text-danger',
      tone === 'neutral' && 'bg-neutral-soft text-neutral-fg',
    ]"
    :data-tone="tone"
  >
    <StatusDot :tone="tone" />
    <slot />
  </span>
</template>
