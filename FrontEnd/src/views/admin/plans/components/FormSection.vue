<script setup lang="ts">
/** One section of a settings form: its heading and explanation on the left, its fields on the right. Stacks on phones. */
defineProps<{ title: string, description?: string }>()
</script>

<template>
  <section class="grid gap-4 border-t pt-6 first:border-t-0 first:pt-0 md:grid-cols-[minmax(200px,280px)_1fr] md:gap-10">
    <div class="flex flex-col gap-1">
      <h3 class="m-0 text-sm font-semibold">{{ title }}</h3>
      <p v-if="description" class="m-0 text-[13px] leading-snug text-muted-foreground">{{ description }}</p>
      <slot name="aside" />
    </div>
    <div class="flex min-w-0 flex-col gap-5">
      <slot />
    </div>
  </section>
</template>
