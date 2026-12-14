<script setup lang="ts">
import type { PlanSwitchOffImpact } from '@/services/plans'
import { LoaderCircle } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import StatusDot from '@/components/display/StatusDot.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import FormField from '@/components/form/FormField.vue'
import Textarea from '@/components/form/Textarea.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { pageError } from '@/lib/forms'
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
    error.value = pageError(failure, 'Couldn\'t work out what this affects. Please try again.') ?? 'Couldn\'t work out what this affects. Please try again.'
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
    { count: value.subscriptionsCancelled, tone: 'danger' as const, text: `${plural(value.subscriptionsCancelled, 'subscription', 'subscriptions')} with unpaid invoices ${value.subscriptionsCancelled === 1 ? 'is' : 'are'} cancelled now, along with ${plural(value.planInvoicesCancelled, 'invoice', 'invoices')}.` },
    { count: value.extrasInvoicesCancelled, tone: 'warning' as const, text: `${plural(value.extrasInvoicesCancelled, 'extras invoice is', 'extras invoices are')} cancelled. ${value.extrasInvoicesCancelled === 1 ? 'Its subscription is' : 'Their subscriptions are'} paid, so they keep running.` },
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
    error.value = pageError(failure, 'Something went wrong. Please try again.')
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <Dialog :open="open" @update:open="value => !value && !saving && emit('cancel')">
    <DialogContent class="sm:max-w-[560px]" :show-close-button="false">
      <form v-scroll-to-error class="flex flex-col gap-4" novalidate @submit.prevent="confirm">
        <DialogHeader>
          <DialogTitle class="text-lg">Switch off {{ planName }}?</DialogTitle>
          <DialogDescription>It stops being sold at once. Switching it back on later sells it again but doesn't undo anything below.</DialogDescription>
        </DialogHeader>

        <div v-if="loading" class="flex flex-col gap-2.5 py-1" role="status" aria-label="Working out what this affects">
          <div v-for="line in 5" :key="line" class="flex items-center gap-2.5">
            <Skeleton class="size-2 shrink-0 rounded-full" />
            <Skeleton :class="['h-3.5', line === 2 ? 'w-3/5' : 'w-4/5']" />
          </div>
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
          <Textarea
            v-bind="field"
            v-model="reason"
            rows="3"
            :maxlength="REASON_MAX"
            placeholder="For example, replaced by Business 2027"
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
