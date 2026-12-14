<script setup lang="ts" generic="T extends string | boolean">
import { computed, inject } from 'vue'
import { radioCardGroupKey } from './radioCardGroup'

/** One choice of a radio group, drawn as a bordered card with a title and a line of help. Red while its group has an error. */
defineOptions({ inheritAttrs: false })
const props = defineProps<{ value: T, name: string, title: string, disabled?: boolean }>()
const model = defineModel<T | null>({ required: true })

const group = inject(radioCardGroupKey, null)
const errorId = computed(() => group?.errorId.value)
</script>

<template>
  <label
    :class="[
      'flex min-h-11 flex-[1_1_240px] items-start gap-2.5 rounded-[10px] border px-3.5 py-3',
      errorId ? 'border-2 border-danger' : model === props.value ? 'border-foreground ring-1 ring-foreground ring-inset' : 'border-input',
      disabled ? 'cursor-default opacity-70' : 'cursor-pointer hover:border-c2 has-disabled:cursor-default has-disabled:opacity-70',
    ]"
  >
    <input
      v-model="model"
      v-bind="$attrs"
      type="radio"
      :name="name"
      :value="value"
      :disabled="disabled"
      :aria-invalid="errorId ? 'true' : undefined"
      :aria-describedby="errorId"
      class="mt-0.5 size-4 shrink-0 accent-primary"
    >
    <span class="flex flex-col gap-0.5">
      <span class="text-sm font-medium">{{ title }}</span>
      <span class="text-[13px] leading-snug text-muted-foreground"><slot /></span>
    </span>
  </label>
</template>
