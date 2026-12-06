<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { Search } from '@lucide/vue'

/** The search box of a list toolbar. Other attributes go to the input. */
defineOptions({ inheritAttrs: false })

withDefaults(defineProps<{
  /** Read by screen readers; the placeholder says what is searched. */
  label: string
  placeholder?: string
  class?: HTMLAttributes['class']
}>(), { placeholder: 'Search' })

const model = defineModel<string>({ default: '' })
</script>

<template>
  <label
    :class="[
      'flex h-9 w-full items-center gap-2 rounded-lg border bg-card px-2.5 text-muted-foreground focus-within:border-ring sm:w-[260px]',
      $props.class,
    ]"
  >
    <Search class="size-[15px] shrink-0" aria-hidden="true" />
    <span class="sr-only">{{ label }}</span>
    <input
      v-bind="$attrs"
      v-model="model"
      type="search"
      :placeholder="placeholder"
      class="min-w-0 flex-1 bg-transparent text-[13px] text-foreground outline-none placeholder:text-muted-foreground"
    >
  </label>
</template>
