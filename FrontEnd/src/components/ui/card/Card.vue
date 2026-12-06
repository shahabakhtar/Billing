<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { cn } from 'cn'

const props = withDefaults(defineProps<{
  class?: HTMLAttributes['class']
  size?: 'default' | 'sm'
  /** The element to render, e.g. "section" for a card that is a page landmark. */
  as?: string
}>(), {
  size: 'default',
  as: 'div',
})
</script>

<template>
  <component
    :is="as"
    data-slot="card"
    :data-size="size"
    :class="cn('group/card flex min-w-0 flex-col rounded-xl border bg-card text-sm text-card-foreground shadow-xs', props.class)"
  >
    <slot />
  </component>
</template>
