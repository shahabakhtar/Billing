<script setup lang="ts">
/** The title row at the top of every admin page: heading, optional description, actions on the right. */
defineProps<{
  title: string
  description?: string
}>()
</script>

<template>
  <div class="flex flex-wrap items-end justify-between gap-3">
    <div>
      <h1 class="text-[22px] font-semibold tracking-[-0.015em] md:text-[26px]">
        {{ title }}
      </h1>
      <p v-if="description || $slots.description" class="mt-1 max-w-[640px] text-sm leading-normal text-muted-foreground">
        <slot name="description">
          {{ description }}
        </slot>
      </p>
    </div>
    <div v-if="$slots.actions" class="flex flex-wrap gap-2">
      <slot name="actions" />
    </div>
  </div>
</template>
