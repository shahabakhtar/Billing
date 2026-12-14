<script setup lang="ts" generic="T extends string">
import { computed } from 'vue'
import FieldError from './FieldError.vue'

/**
 * A choice shown as round pills instead of a dropdown, for short lists such as company size. One value at a time;
 * `clearable` lets a second click on the chosen pill clear it (for optional questions). Arrow keys move between pills.
 *
 *   <PillGroup id="size" label="Company size" v-model="size" :options="sizeOptions" :error="errors.size" />
 */
const props = defineProps<{
  id: string
  label: string
  options: { value: T, label: string }[]
  error?: string
  optional?: boolean
  clearable?: boolean
  disabled?: boolean
}>()

const model = defineModel<T | null | undefined>()
const errorId = computed(() => `${props.id}-error`)

function choose(value: T) {
  model.value = props.clearable && model.value === value ? null : value
}

function move(event: KeyboardEvent, index: number) {
  const step = event.key === 'ArrowRight' || event.key === 'ArrowDown' ? 1 : event.key === 'ArrowLeft' || event.key === 'ArrowUp' ? -1 : 0
  if (!step) return
  event.preventDefault()
  const next = (index + step + props.options.length) % props.options.length
  const buttons = (event.currentTarget as HTMLElement).parentElement?.querySelectorAll<HTMLButtonElement>('button')
  buttons?.[next]?.focus()
  choose(props.options[next]!.value)
}
</script>

<template>
  <fieldset
    :id="id"
    :disabled="disabled"
    class="m-0 flex min-w-0 flex-col gap-2 border-0 p-0"
  >
    <legend class="mb-2 p-0 text-sm font-medium">
      {{ label }}
      <span v-if="optional" class="font-normal text-muted-foreground">(optional)</span>
    </legend>
    <div role="radiogroup" :aria-label="label" class="flex flex-wrap gap-2">
      <button
        v-for="(option, index) in options"
        :key="option.value"
        type="button"
        role="radio"
        :aria-checked="model === option.value"
        :aria-invalid="error ? 'true' : undefined"
        :aria-describedby="error ? errorId : undefined"
        :tabindex="model === option.value || (!model && index === 0) ? 0 : -1"
        :class="[
          'inline-flex h-9 items-center rounded-full border px-3.5 text-sm whitespace-nowrap transition-colors disabled:cursor-not-allowed disabled:opacity-60',
          model === option.value
            ? 'border-foreground bg-foreground text-background'
            : 'bg-card hover:border-muted-foreground',
          error && 'border-2 border-danger',
        ]"
        :data-test="`${id}-${option.value}`"
        @click="choose(option.value)"
        @keydown="move($event, index)"
      >
        {{ option.label }}
      </button>
    </div>
    <FieldError v-if="error" :id="errorId" role="alert">{{ error }}</FieldError>
  </fieldset>
</template>
