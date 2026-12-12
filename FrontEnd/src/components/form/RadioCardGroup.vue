<script setup lang="ts">
import { computed } from 'vue'
import FieldError from './FieldError.vue'

const props = defineProps<{
  id: string
  label: string
  /** Keeps the label for screen readers only, when a heading next to the group already says it. */
  hideLabel?: boolean
  error?: string
  disabled?: boolean
  stacked?: boolean
}>()

const errorId = computed(() => `${props.id}-error`)
</script>

<template>
  <fieldset
    :id="id"
    :disabled="disabled"
    :aria-invalid="error ? 'true' : undefined"
    :aria-describedby="error ? errorId : undefined"
    class="m-0 flex min-w-0 flex-col gap-1.5 border-0 p-0"
  >
    <legend :class="hideLabel ? 'sr-only' : 'mb-1.5 p-0 text-sm font-medium'">{{ label }}</legend>
    <!-- A grid when stacked: RadioCard's flex-basis would otherwise become its height in a column. -->
    <div :class="stacked ? 'grid gap-2.5' : 'flex flex-wrap gap-2.5'">
      <slot />
    </div>
    <FieldError v-if="error" :id="errorId" role="alert">{{ error }}</FieldError>
  </fieldset>
</template>
