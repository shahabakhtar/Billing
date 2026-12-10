<script setup lang="ts">
/**
 * A solid pill for a label that is not a status, such as "Required": black with white text in light mode,
 * white with black text in dark mode. For on/off states use StatusCapsule.
 *
 *   <LabelCapsule>Required</LabelCapsule>
 */
</script>

<template>
  <span class="inline-flex h-6 items-center rounded-full bg-foreground px-2.5 text-xs leading-none font-medium whitespace-nowrap text-background">
    <slot />
  </span>
</template>
