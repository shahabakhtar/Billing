<script setup lang="ts">
import { useId } from 'vue'
import { Checkbox } from '@/components/ui/checkbox'

/**
 * A checkbox with its label, and an optional hint under it. Clicking the label toggles it.
 * Other attributes (such as data-test) go to the checkbox itself.
 *
 *   <CheckboxField v-model="hasUntil" label="Enable it again automatically" />
 */
defineOptions({ inheritAttrs: false })
const props = defineProps<{ label: string, hint?: string, id?: string, disabled?: boolean }>()
const model = defineModel<boolean>({ default: false })

const fallbackId = useId()
const inputId = props.id ?? fallbackId
const hintId = `${inputId}-hint`
</script>

<template>
  <div class="flex flex-col gap-0.5">
    <label :for="inputId" :class="['flex min-h-8 items-center gap-2.5 text-sm', disabled ? 'cursor-not-allowed opacity-50' : 'cursor-pointer']">
      <Checkbox
        :id="inputId"
        v-bind="$attrs"
        :model-value="model"
        :disabled="disabled"
        :aria-describedby="hint ? hintId : undefined"
        @update:model-value="value => model = value === true"
      />
      {{ label }}
    </label>
    <span v-if="hint" :id="hintId" class="pl-6.5 text-[13px] text-muted-foreground">{{ hint }}</span>
  </div>
</template>
