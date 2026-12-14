<script setup lang="ts">
import { computed, provide } from 'vue'
import FieldError from './FieldError.vue'
import { radioCardGroupKey } from './radioCardGroup'

// While invalid, every RadioCard inside marks its own radio (aria-invalid) and turns red; the fieldset carries no state.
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
provide(radioCardGroupKey, { errorId: computed(() => props.error ? errorId.value : undefined) })
</script>

<template>
  <fieldset
    :id="id"
    :disabled="disabled"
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
