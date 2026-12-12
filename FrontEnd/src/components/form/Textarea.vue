<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { cn } from 'cn'

const props = defineProps<{ class?: HTMLAttributes['class'] }>()
const model = defineModel<string>({ default: '' })
</script>

<template>
  <textarea
    v-model="model"
    data-slot="textarea"
    :class="cn(
      'min-h-16 w-full min-w-0 resize-y rounded-lg border border-input bg-card px-3 py-2.5 text-base leading-normal outline-none transition-colors placeholder:text-muted-foreground hover:border-c2 focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/20 aria-invalid:border-2 aria-invalid:border-danger aria-invalid:ring-3 aria-invalid:ring-danger/15 aria-invalid:hover:border-danger aria-invalid:focus-visible:border-danger disabled:cursor-not-allowed disabled:bg-muted disabled:opacity-50 md:text-sm',
      props.class,
    )"
  />
</template>
