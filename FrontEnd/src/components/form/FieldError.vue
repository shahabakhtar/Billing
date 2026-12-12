<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { CircleAlert } from '@lucide/vue'
import { cn } from 'cn'

/** A red message under an invalid field. Give it the id the input's aria-describedby points at. */
const props = defineProps<{ id: string, class?: HTMLAttributes['class'] }>()
</script>

<template>
  <p :id="id" :class="cn('flex items-center gap-1.5 text-[13px] font-medium text-danger', props.class)">
    <CircleAlert class="size-3.5 shrink-0" aria-hidden="true" />
    <slot />
  </p>
</template>
