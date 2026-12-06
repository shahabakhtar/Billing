<script setup lang="ts">
/** Shown in place of a list or table that has nothing to show. Put a next step in the default slot. */
defineProps<{
  title: string
  description?: string
}>()
</script>

<template>
  <div class="flex flex-col items-center gap-1.5 px-4 py-14 text-center" data-test="empty">
    <span class="text-[15px] font-medium">{{ title }}</span>
    <span v-if="description" class="text-[13px] text-muted-foreground">{{ description }}</span>
    <div v-if="$slots.default" class="mt-1.5">
      <slot />
    </div>
  </div>
</template>
