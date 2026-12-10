<script setup lang="ts">
import type { ApplicationDetails, ApplicationFeature, FeatureDisabledReason } from '@/services/applications'
import { LoaderCircle } from '@lucide/vue'
import { computed, nextTick, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import AppAlert from '@/components/feedback/AppAlert.vue'
import FormField from '@/components/form/FormField.vue'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { disableFeature } from '@/services/applications'

/** Disables a feature for every organization, or changes the reason and message of one already disabled. */
const props = defineProps<{ applicationId: string, applicationName: string, feature: ApplicationFeature | null }>()
const emit = defineEmits<{ saved: [application: ApplicationDetails], cancel: [] }>()

const MESSAGE_MAX = 500
const reasons: { value: FeatureDisabledReason, help: string }[] = [
  { value: 'Maintenance', help: 'Planned work.' },
  { value: 'Incident', help: 'It\'s broken or there\'s an outage.' },
  { value: 'Security', help: 'A vulnerability is being fixed.' },
  { value: 'Deprecated', help: 'It\'s being retired. It stays disabled until someone enables it.' },
  { value: 'Other', help: 'Anything else. A message for customers is required.' },
]

const reason = ref<FeatureDisabledReason | null>(null)
const message = ref('')
const hasUntil = ref(false)
const until = ref('')
const tried = ref(false)
const saving = ref(false)
const serverErrors = ref<{ reason?: string, message?: string, until?: string }>({})
const error = ref<string | null>(null)

const changing = computed(() => !!props.feature?.isDisabled)

watch(() => props.feature, (feature) => {
  if (!feature) return
  reason.value = feature.isDisabled ? feature.disabledReason ?? null : null
  message.value = feature.isDisabled ? feature.disabledMessage ?? '' : ''
  hasUntil.value = feature.isDisabled && !!feature.disabledUntil
  until.value = feature.isDisabled && feature.disabledUntil ? toLocalInput(new Date(feature.disabledUntil)) : ''
  tried.value = false
  serverErrors.value = {}
  error.value = null
}, { immediate: true })
watch(reason, () => { serverErrors.value = { ...serverErrors.value, reason: undefined, message: undefined } })
watch(message, () => { serverErrors.value = { ...serverErrors.value, message: undefined } })
watch([hasUntil, until], () => { serverErrors.value = { ...serverErrors.value, until: undefined } })
watch(reason, (value) => {
  if (value === 'Deprecated') hasUntil.value = false
})

function toLocalInput(date: Date) {
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`
}

const timeZone = (() => {
  const offset = -new Date().getTimezoneOffset()
  const sign = offset < 0 ? '-' : '+'
  const abs = Math.abs(offset)
  return `UTC${sign}${String(Math.floor(abs / 60)).padStart(2, '0')}:${String(abs % 60).padStart(2, '0')}`
})()

const reasonError = computed(() => serverErrors.value.reason ?? (tried.value && !reason.value ? 'Choose a reason.' : undefined))
const messageError = computed(() => {
  if (serverErrors.value.message) return serverErrors.value.message
  if (message.value.trim().length > MESSAGE_MAX) return `Use at most ${MESSAGE_MAX} characters.`
  if (tried.value && reason.value === 'Other' && !message.value.trim()) return 'Enter a message for customers when the reason is Other.'
  return undefined
})
const untilError = computed(() => {
  if (serverErrors.value.until) return serverErrors.value.until
  if (!tried.value || !hasUntil.value) return undefined
  if (!until.value) return 'Choose when to enable it again.'
  return new Date(until.value).getTime() <= Date.now() ? 'Choose a time in the future.' : undefined
})

async function save() {
  if (!props.feature) return
  tried.value = true
  if (reasonError.value || messageError.value || untilError.value) {
    await nextTick()
    const first = reasonError.value ? 'disable-reason-Maintenance' : messageError.value ? 'disable-message' : 'disable-until'
    document.getElementById(first)?.focus()
    return
  }
  saving.value = true
  error.value = null
  try {
    const saved = await disableFeature(props.applicationId, props.feature.id, {
      reason: reason.value!,
      message: message.value.trim() || undefined,
      until: hasUntil.value ? new Date(until.value).toISOString() : undefined,
    })
    toast.success(changing.value ? `${props.feature.name}: reason saved` : `${props.feature.name} disabled`)
    emit('saved', saved)
  }
  catch (failure) {
    const keyed = (key: string) => failure instanceof ApiError
      ? failure.errors.find(item => String(item.key ?? '').toLowerCase() === key)?.message ?? undefined
      : undefined
    serverErrors.value = { reason: keyed('reason'), message: keyed('message'), until: keyed('until') }
    if (!serverErrors.value.reason && !serverErrors.value.message && !serverErrors.value.until)
      error.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <Dialog :open="!!feature" @update:open="value => !value && !saving && emit('cancel')">
    <DialogContent class="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-[560px]" :show-close-button="false">
      <form v-if="feature" class="flex flex-col gap-5" novalidate @submit.prevent="save">
        <DialogHeader>
          <DialogTitle class="text-lg">
            {{ changing ? `Change why ${feature.name} is disabled` : `Disable ${feature.name} in ${applicationName}` }}
          </DialogTitle>
          <DialogDescription>
            {{ changing
              ? 'Customers see the new message straight away. The change is added to the history.'
              : `Every organization loses ${feature.name} straight away, whatever its plan. Plans, subscriptions and invoices don't change.` }}
          </DialogDescription>
        </DialogHeader>

        <fieldset class="flex flex-col gap-1.5" :aria-describedby="reasonError ? 'disable-reason-error' : undefined">
          <legend class="mb-1.5 text-sm font-medium">Reason</legend>
          <label
            v-for="option in reasons"
            :key="option.value"
            :class="[
              'flex min-h-11 cursor-pointer items-start gap-2.5 rounded-lg border px-3 py-2.5 hover:border-c2',
              reason === option.value ? 'border-foreground' : 'border-input',
            ]"
          >
            <input
              :id="`disable-reason-${option.value}`"
              v-model="reason"
              type="radio"
              name="disable-reason"
              :value="option.value"
              class="mt-0.5 size-4 shrink-0 accent-primary"
              :data-test="`reason-${option.value}`"
            >
            <span class="flex flex-col">
              <span class="text-sm font-medium">{{ option.value }}</span>
              <span class="text-[13px] leading-snug text-muted-foreground">{{ option.help }}</span>
            </span>
          </label>
          <span v-if="reasonError" id="disable-reason-error" role="alert" class="text-[13px] font-medium text-danger">{{ reasonError }}</span>
        </fieldset>

        <FormField
          id="disable-message"
          :label="reason === 'Other' ? 'Message for customers' : 'Message for customers (optional)'"
          :error="messageError"
          :hint="`Shown in the product while the feature is off. ${message.length} of ${MESSAGE_MAX} characters.`"
          v-slot="field"
        >
          <textarea
            v-bind="field"
            v-model="message"
            rows="3"
            :maxlength="MESSAGE_MAX"
            placeholder="For example, Exports are paused for maintenance and will be back by 18:00."
            class="min-h-22 w-full resize-y rounded-lg border border-input bg-card px-3 py-2.5 text-base leading-normal outline-none placeholder:text-muted-foreground hover:border-c2 focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/20 aria-invalid:border-2 aria-invalid:border-danger aria-invalid:ring-3 aria-invalid:ring-danger/15 md:text-sm"
            data-test="disable-message"
          />
        </FormField>

        <span v-if="reason === 'Deprecated'" class="text-[13px] text-muted-foreground" data-test="deprecated-no-end">A deprecated feature stays disabled until someone enables it.</span>
        <div v-else class="flex flex-col gap-2">
          <label class="flex min-h-8 cursor-pointer items-center gap-2.5 text-sm">
            <Checkbox :model-value="hasUntil" data-test="disable-has-until" @update:model-value="value => hasUntil = value === true" />
            Enable it again automatically
          </label>
          <FormField
            v-if="hasUntil"
            id="disable-until"
            label="Enable again at"
            :error="untilError"
            :hint="`In your time zone (${timeZone}). It must be in the future.`"
            v-slot="field"
          >
            <Input v-bind="field" v-model="until" type="datetime-local" data-test="disable-until" />
          </FormField>
          <span v-else class="text-[13px] text-muted-foreground">It stays disabled until someone enables it.</span>
        </div>

        <AppAlert v-if="error" variant="danger" :title="error" />

        <DialogFooter>
          <Button type="button" variant="outline" :disabled="saving" @click="emit('cancel')">Cancel</Button>
          <Button type="submit" :disabled="saving" data-test="disable-save">
            <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
            {{ changing ? 'Save changes' : `Disable ${feature.name}` }}
          </Button>
        </DialogFooter>
      </form>
    </DialogContent>
  </Dialog>
</template>
