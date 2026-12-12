<script setup lang="ts">
import { Check, LoaderCircle, X } from '@lucide/vue'
import { watchDebounced } from '@vueuse/core'
import { watch } from 'vue'
import { Input } from '@/components/ui/input'

defineOptions({ inheritAttrs: false })

export type EmailCheckStatus = 'idle' | 'checking' | 'available' | 'taken'

// check answers true when the email is taken. It runs only once the email's format is valid.
const props = defineProps<{ check: (email: string) => Promise<boolean> }>()
const model = defineModel<string>({ required: true })
const status = defineModel<EmailCheckStatus>('status', { default: 'idle' })

const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
let requestId = 0

watch(model, (value) => {
  requestId += 1
  status.value = emailPattern.test(value.trim()) ? 'checking' : 'idle'
})

watchDebounced(model, async (value) => {
  const email = value.trim()
  if (!emailPattern.test(email)) {
    status.value = 'idle'
    return
  }

  const current = ++requestId
  status.value = 'checking'
  try {
    const taken = await props.check(email)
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
      type="email"
      autocomplete="email"
      v-bind="$attrs"
      class="pr-9"
      :aria-invalid="status === 'taken' ? 'true' : ($attrs['aria-invalid'] as string | undefined)"
    />

    <!-- checking spinner -->
    <LoaderCircle
      v-if="status === 'checking'"
      class="pointer-events-none absolute top-1/2 right-3 size-4 -translate-y-1/2 animate-spin text-muted-foreground"
      aria-hidden="true"
    />

    <!-- available checkmark -->
    <Check
      v-else-if="status === 'available'"
      class="pointer-events-none absolute top-1/2 right-3 size-4 -translate-y-1/2 text-success"
      aria-hidden="true"
    />

    <!-- taken X -->
    <X
      v-else-if="status === 'taken'"
      class="pointer-events-none absolute top-1/2 right-3 size-4 -translate-y-1/2 text-danger"
      aria-hidden="true"
    />
  </div>
</template>
