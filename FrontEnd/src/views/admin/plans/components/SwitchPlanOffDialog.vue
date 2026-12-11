<script setup lang="ts">
import type { PlanSwitchOffImpact } from '@/services/plans'
import { LoaderCircle } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import StatusDot from '@/components/display/StatusDot.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import FormField from '@/components/form/FormField.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { getSwitchOffImpact, switchPlanOff } from '@/services/plans'

/** Confirms switching a published plan off: what it does to subscriptions and invoices, and a required reason. */
const props = defineProps<{ open: boolean, planId: string | null, planName: string, rowVersion?: number }>()
const emit = defineEmits<{ done: [], cancel: [] }>()

const REASON_MAX = 500
const impact = ref<PlanSwitchOffImpact | null>(null)
const loading = ref(false)
const saving = ref(false)
const reason = ref('')
const tried = ref(false)
const error = ref<string | null>(null)

watch(() => [props.open, props.planId] as const, async ([open, id]) => {
  if (!open || !id) return
  impact.value = null
  reason.value = ''
  tried.value = false
  error.value = null
  loading.value = true
  try {
    impact.value = await getSwitchOffImpact(id)
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Couldn\'t work out what this affects. Please try again.'
  }
  finally {
    loading.value = false
  }
}, { immediate: true })

const plural = (count: number, one: string, many: string) => `${count} ${count === 1 ? one : many}`

const lines = computed(() => {
  const value = impact.value
  if (!value) return []
  const all = [
    { count: value.trialsEnded, tone: 'info' as const, text: `${plural(value.trialsEnded, 'organization', 'organizations')} in their trial: the trial ends now, the first invoice is cancelled, and they can start a trial on another plan.` },
    { count: value.subscriptionsSuspended, tone: 'danger' as const, text: `${plural(value.subscriptionsSuspended, 'subscription', 'subscriptions')} with unpaid invoices ${value.subscriptionsSuspended === 1 ? 'is' : 'are'} suspended now, and ${plural(value.planInvoicesVoided, 'invoice is', 'invoices are')} voided.` },
    { count: value.extrasInvoicesVoided, tone: 'warning' as const, text: `${plural(value.extrasInvoicesVoided, 'extras invoice is', 'extras invoices are')} voided. ${value.extrasInvoicesVoided === 1 ? 'Its subscription is' : 'Their subscriptions are'} paid, so they keep running.` },
    { count: value.subscriptionsNotRenewing, tone: 'neutral' as const, text: `${plural(value.subscriptionsNotRenewing, 'paid subscription runs', 'paid subscriptions run')} to the end of the cycle and then ${value.subscriptionsNotRenewing === 1 ? 'doesn\'t' : 'don\'t'} renew.` },
    { count: value.paymentsFailed, tone: 'warning' as const, text: `${plural(value.paymentsFailed, 'online payment', 'online payments')} in progress ${value.paymentsFailed === 1 ? 'is' : 'are'} marked failed.` },
  ]
  return all.filter(line => line.count > 0)
})

const reasonError = computed(() => tried.value && !reason.value.trim()
  ? 'Enter why you\'re switching it off. It\'s saved on every invoice and subscription it changes.'
  : undefined)

async function confirm() {
  tried.value = true
  if (reasonError.value || !props.planId) return
  saving.value = true
  error.value = null
  try {
    await switchPlanOff(props.planId, reason.value.trim(), props.rowVersion)
    toast.success(`${props.planName} is switched off`)
    emit('done')
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <Dialog :open="open" @update:open="value => !value && !saving && emit('cancel')">
    <DialogContent class="sm:max-w-[560px]" :show-close-button="false">
      <form class="flex flex-col gap-4" novalidate @submit.prevent="confirm">
        <DialogHeader>
          <DialogTitle class="text-lg">Switch off {{ planName }}?</DialogTitle>
          <DialogDescription>It stops being sold at once. Switching it back on later sells it again but doesn't undo anything below.</DialogDescription>
        </DialogHeader>

        <div v-if="loading" class="flex justify-center py-4 text-muted-foreground">
          <LoaderCircle class="size-5 animate-spin" aria-label="Loading" />
        </div>
        <ul v-else-if="impact" class="flex flex-col gap-2.5 text-sm leading-normal" data-test="switch-off-impact">
          <li v-for="line in lines" :key="line.text" class="flex items-start gap-2.5">
            <StatusDot :tone="line.tone" class="mt-1.5" />
            <span>{{ line.text }}</span>
          </li>
          <li v-if="!lines.length" class="text-muted-foreground">No organization is on this plan, so nothing else changes.</li>
        </ul>

        <FormField
          id="switch-off-reason"
          label="Reason"
          :error="reasonError"
          hint="Saved as “Plan switched off: your reason”."
          v-slot="field"
        >
          <textarea
            v-bind="field"
            v-model="reason"
            rows="3"
            :maxlength="REASON_MAX"
            placeholder="For example, replaced by Business 2027"
            class="min-h-22 w-full resize-y rounded-lg border border-input bg-card px-3 py-2.5 text-base leading-normal outline-none placeholder:text-muted-foreground hover:border-c2 focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/20 aria-invalid:border-2 aria-invalid:border-danger aria-invalid:ring-3 aria-invalid:ring-danger/15 md:text-sm"
            data-test="switch-off-reason"
          />
        </FormField>

        <AppAlert v-if="error" variant="danger" :title="error" />

        <DialogFooter>
          <Button type="button" variant="outline" :disabled="saving" @click="emit('cancel')">Keep on sale</Button>
          <Button type="submit" :disabled="saving || loading" data-test="confirm-switch-off">
            <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
            Switch off {{ planName }}
          </Button>
        </DialogFooter>
      </form>
    </DialogContent>
  </Dialog>
</template>
