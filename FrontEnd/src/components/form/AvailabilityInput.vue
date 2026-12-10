<script setup lang="ts">
import { Check, LoaderCircle, X } from '@lucide/vue'
import { watchDebounced } from '@vueuse/core'
import { watch } from 'vue'
import { Input } from '@/components/ui/input'

defineOptions({ inheritAttrs: false })

export type AvailabilityStatus = 'idle' | 'checking' | 'available' | 'taken'

/**
 * A text input that asks the server, while the user types, whether the value is already used, and shows a
 * spinner, a tick or a cross. `check` answers true when the value is taken. Blank values are not checked.
 *
 *   <AvailabilityInput v-model="name" v-model:status="nameStatus" :check="value => regionNameTaken(value).then(r => r.taken)" />
 */
const props = defineProps<{ check: (value: string) => Promise<boolean> }>()

const model = defineModel<string>({ required: true })
const status = defineModel<AvailabilityStatus>('status', { default: 'idle' })

let requestId = 0

watch(model, (value) => {
  requestId += 1
  status.value = value.trim() ? 'checking' : 'idle'
})

watchDebounced(model, async (value) => {
  const text = value.trim()
  if (!text) {
    status.value = 'idle'
    return
  }

  const current = ++requestId
  status.value = 'checking'
  try {
    const taken = await props.check(text)
    if (current !== requestId) return
    status.value = taken ? 'taken' : 'available'
  }
  catch {
    if (current !== requestId) return
    status.value = 'idle'
  }
}, { debounce: 400 })
</script>

<template>
  <div class="relative">
    <Input
      v-model="model"
      v-bind="$attrs"
      class="pr-9"
      :aria-invalid="status === 'taken' ? 'true' : ($attrs['aria-invalid'] as string | undefined)"
    />
    <LoaderCircle
      v-if="status === 'checking'"
      class="pointer-events-none absolute top-1/2 right-3 size-4 -translate-y-1/2 animate-spin text-muted-foreground"
      aria-hidden="true"
    />
    <Check
      v-else-if="status === 'available'"
      class="pointer-events-none absolute top-1/2 right-3 size-4 -translate-y-1/2 text-success"
      aria-hidden="true"
    />
    <X
      v-else-if="status === 'taken'"
      class="pointer-events-none absolute top-1/2 right-3 size-4 -translate-y-1/2 text-danger"
      aria-hidden="true"
    />
  </div>
</template>
