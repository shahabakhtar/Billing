<script setup lang="ts">
import { computed } from 'vue'
import { Label } from '@/components/ui/label'
import FieldError from './FieldError.vue'

/**
 * Label, control, and either a red error or a grey hint below it. The slot receives the attributes the control
 * needs (`id`, `aria-invalid`, `aria-describedby`) so the label and message are always linked to it:
 *
 *   <FormField id="email" label="Email" :error="errors.email" v-slot="field">
 *     <Input v-model="email" v-bind="field" />
 *   </FormField>
 */
const props = defineProps<{
  id: string
  label: string
  error?: string
  hint?: string
  /** Shows "(optional)" after the label. */
  optional?: boolean
}>()

const messageId = computed(() => `${props.id}-message`)
const control = computed(() => ({
  'id': props.id,
  'aria-invalid': props.error ? ('true' as const) : undefined,
  'aria-describedby': props.error || props.hint ? messageId.value : undefined,
}))
</script>

<template>
  <div class="flex flex-col gap-1.5">
    <div class="flex items-baseline justify-between gap-2">
      <Label :for="id">
        {{ label }}
        <span v-if="optional" class="font-normal text-muted-foreground">(optional)</span>
      </Label>
      <slot name="label-end" />
    </div>
    <slot v-bind="control" />
    <FieldError v-if="error" :id="messageId">
      {{ error }}
    </FieldError>
    <p v-else-if="hint" :id="messageId" class="text-[13px] text-muted-foreground">
      {{ hint }}
    </p>
  </div>
</template>
