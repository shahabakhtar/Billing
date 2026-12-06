<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { cn } from 'cn'

const props = withDefaults(defineProps<{
  class?: HTMLAttributes['class']
  /** The heading level this title is in the page, e.g. "h2". */
  as?: string
}>(), {
  as: 'div',
})
</script>

<template>
  <component
    :is="as"
    data-slot="card-title"
    :class="cn('text-[15px] leading-snug font-semibold group-data-[size=sm]/card:text-sm', props.class)"
  >
    <slot />
  </component>
</template>
