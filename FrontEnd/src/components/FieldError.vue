<script setup lang="ts">
import { CircleAlert } from '@lucide/vue'

/** A red message under an invalid field. Give it the id the input's aria-describedby points at. */
defineProps<{ id: string }>()
</script>

<template>
  <p :id="id" class="flex items-center gap-1.5 text-[13px] font-medium text-danger">
    <CircleAlert class="size-3.5 shrink-0" aria-hidden="true" />
    <slot />
  </p>
</template>
