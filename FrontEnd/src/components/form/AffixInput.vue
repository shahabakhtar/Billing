<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { cn } from 'cn'

// class sizes the box; every other attribute (id, aria-*, inputmode, disabled, data-test) goes to the input.
defineOptions({ inheritAttrs: false })

const props = defineProps<{
  prefix?: string
  suffix?: string
  align?: 'start' | 'end'
  highlight?: boolean
  class?: HTMLAttributes['class']
}>()
const model = defineModel<string>({ default: '' })
</script>

<template>
  <span
    data-slot="affix-input"
    :class="cn(
      'inline-flex h-9 w-full min-w-0 items-center overflow-clip rounded-lg border bg-card transition-colors hover:border-c2 focus-within:border-ring focus-within:ring-3 focus-within:ring-ring/20',
      highlight ? 'border-foreground' : 'border-input',
      'has-[[aria-invalid=true]]:border-2 has-[[aria-invalid=true]]:border-danger has-[[aria-invalid=true]]:ring-3 has-[[aria-invalid=true]]:ring-danger/15 has-[[aria-invalid=true]]:hover:border-danger has-[[aria-invalid=true]]:focus-within:border-danger',
      'has-disabled:cursor-not-allowed has-disabled:bg-muted has-disabled:opacity-50',
      props.class,
    )"
  >
    <span v-if="prefix" class="inline-flex h-full shrink-0 items-center border-r px-2 text-xs text-muted-foreground">{{ prefix }}</span>
    <input
      v-model="model"
      v-bind="$attrs"
      :class="[
        'h-full w-full min-w-0 border-0 bg-transparent px-2.5 text-sm tabular-nums outline-0 disabled:cursor-not-allowed',
        align === 'end' && 'text-right',
      ]"
    >
    <span v-if="suffix" class="shrink-0 pr-3 text-sm text-muted-foreground">{{ suffix }}</span>
  </span>
</template>
