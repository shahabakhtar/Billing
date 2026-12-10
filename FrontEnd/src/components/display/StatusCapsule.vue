<script setup lang="ts">
/**
 * A solid status pill with white text: green when `on` (active, enabled), dark when off (inactive, disabled).
 * Usable in tables, lists and headers.
 *
 *   <StatusCapsule :on="gateway.isActive">{{ gateway.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
 */
defineProps<{ on: boolean }>()
</script>

<template>
  <span
    :class="[
      'inline-flex h-6 items-center rounded-full px-2.5 text-xs leading-none font-medium whitespace-nowrap text-white',
      on ? 'bg-capsule-on' : 'bg-capsule-off',
    ]"
    :data-on="on"
  >
    <slot />
  </span>
</template>
