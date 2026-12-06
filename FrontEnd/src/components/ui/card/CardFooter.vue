<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { cn } from 'cn'

const props = defineProps<{
  class?: HTMLAttributes['class']
}>()
</script>

<template>
  <div
    data-slot="card-footer"
    :class="cn('flex flex-wrap items-center gap-2 border-t border-line-soft px-5 py-3 group-data-[size=sm]/card:px-4', props.class)"
  >
    <slot />
  </div>
</template>
