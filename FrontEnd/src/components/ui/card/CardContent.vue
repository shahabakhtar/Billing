<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { cn } from 'cn'

const props = defineProps<{
  class?: HTMLAttributes['class']
}>()
</script>

<template>
  <div
    data-slot="card-content"
    :class="cn('px-5 py-[18px] group-data-[size=sm]/card:px-4 group-data-[size=sm]/card:py-3', props.class)"
  >
    <slot />
  </div>
</template>
