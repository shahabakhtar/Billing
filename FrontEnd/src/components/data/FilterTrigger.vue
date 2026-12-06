<script setup lang="ts">
import { ChevronDown, CirclePlus } from '@lucide/vue'

/**
 * The toolbar button of FilterSelect and MultiFilterSelect: dashed with a plus while unset ("+ Status"), solid
 * with the choice once set ("Status | Locked"). Use it as the menu trigger (`as-child`).
 */
defineProps<{
  label: string
  /** The chosen value(s) as text; empty while the filter is unset. */
  summary: string
}>()
</script>

<template>
  <button
    type="button"
    :class="[
      'inline-flex h-9 items-center gap-1.5 rounded-lg border bg-card px-3 text-[13px] whitespace-nowrap hover:bg-accent',
      summary ? 'border-foreground' : 'border-dashed border-c2',
    ]"
  >
    <CirclePlus v-if="!summary" class="size-3.5" aria-hidden="true" />
    {{ label }}
    <template v-if="summary">
      <span class="h-4 w-px bg-border" aria-hidden="true" />
      <span class="font-medium" data-test="filter-value">{{ summary }}</span>
    </template>
    <ChevronDown class="size-3.5 text-muted-foreground" aria-hidden="true" />
  </button>
</template>
