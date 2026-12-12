<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { cn } from '@/lib/utils'

/** A grey placeholder in the shape of content that is still loading. Size it with classes: `<Skeleton class="h-6 w-48" />`. */
defineProps<{ class?: HTMLAttributes['class'] }>()
</script>

<template>
  <span aria-hidden="true" data-slot="skeleton" :class="cn('block animate-pulse rounded bg-muted motion-reduce:animate-none', $props.class)" />
</template>
