<script setup lang="ts">
import type { StatusTone } from './status'

/**
 * The small marker before a status label in lists and tables. Colour sits on the dot only; the label next to it
 * stays in normal text colour. Tones and shapes: see ./status.ts.
 */
withDefaults(defineProps<{ tone?: StatusTone }>(), { tone: 'neutral' })
</script>

<template>
  <span
    :class="[
      'inline-block shrink-0',
      tone === 'success' && 'size-[7px] rounded-full bg-success',
      tone === 'info' && 'size-[7px] rounded-full ring-[1.5px] ring-info ring-inset',
      tone === 'warning' && 'mx-px size-1.5 rotate-45 rounded-[1px] bg-warning',
      tone === 'danger' && 'size-[7px] rounded-[2px] bg-danger',
      tone === 'neutral' && 'size-[7px] rounded-full bg-neutral opacity-70',
    ]"
    :data-tone="tone"
    aria-hidden="true"
  />
</template>
