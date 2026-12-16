<script setup lang="ts">
withDefaults(defineProps<{ name: string, size?: 'sm' | 'md' | 'lg' }>(), { size: 'md' })
</script>

<template>
  <span
    aria-hidden="true"
    :class="[
      'inline-flex shrink-0 items-center justify-center border border-primary bg-primary font-semibold text-primary-foreground',
      size === 'sm' && 'size-7 rounded-md text-xs',
      size === 'md' && 'size-9 rounded-lg text-sm',
      size === 'lg' && 'size-14 rounded-xl text-[22px]',
    ]"
  >{{ name.trim().charAt(0).toUpperCase() || '+' }}</span>
</template>
