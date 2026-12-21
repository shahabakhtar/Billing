<script setup lang="ts">
import type { CancelInvoiceResult, InvoiceCancelChoice } from '@/services/invoices'
import { computed, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import AppAlert from '@/components/feedback/AppAlert.vue'
import FormField from '@/components/form/FormField.vue'
import PillGroup from '@/components/form/PillGroup.vue'
import RadioCard from '@/components/form/RadioCard.vue'
import RadioCardGroup from '@/components/form/RadioCardGroup.vue'
import Textarea from '@/components/form/Textarea.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { vScrollToError } from '@/directives/scrollToError'
import { fieldErrors, pageError } from '@/lib/forms'
import { cancelInvoice } from '@/services/invoices'
import { formatDay } from '@/views/admin/organizations/organizationOptions'
import { daysBetween, daysLeft, dueDateAfter } from '../../invoiceDueDates'

/**
 * Cancels an invoice before its due date, and either issues a replacement or ends the subscription. With
 * `reasonOnly` (an extras invoice) only a reason is asked: the subscription carries on. Open while `open` is true.
 */
const props = defineProps<{
  open: boolean
  invoiceId: string
  number: string
  organizationName: string
  dueOn: string
  latestDueOn: string
  canReissue: boolean
  movesTrial: boolean
  extrasText?: string
  reasonOnly?: boolean
}>()
const emit = defineEmits<{ close: [], cancelled: [result: CancelInvoiceResult] }>()

const fields = ['reason', 'choice', 'dueOn']
const reason = ref('')
const choice = ref<InvoiceCancelChoice>('IssueNewInvoice')
const days = ref<string | null>(null)
const errors = ref<Record<string, string>>({})
const formError = ref<string | null>(null)
const saving = ref(false)

const available = computed(() => daysLeft(props.dueOn, props.latestDueOn))
const options = computed(() => Array.from({ length: available.value + 1 }, (_, index) => ({ value: String(index), label: index === 0 ? 'Same' : `+${index}d` })))
const newDueOn = computed(() => days.value === null ? null : dueDateAfter(props.dueOn, Number(days.value)))
const issuing = computed(() => !props.reasonOnly && choice.value === 'IssueNewInvoice')
const alreadyAtLimit = computed(() => daysBetween(props.dueOn, props.latestDueOn) <= 0)

watch(() => props.open, (open) => {
  if (!open) return
  reason.value = ''
  choice.value = props.canReissue ? 'IssueNewInvoice' : 'CancelSubscription'
  days.value = String(Math.min(3, available.value))
  errors.value = {}
  formError.value = null
}, { immediate: true })
watch(reason, () => delete errors.value.reason)
watch(days, () => delete errors.value.dueOn)

async function submit() {
  if (saving.value) return
  formError.value = null
  const found: Record<string, string> = {}
  if (!reason.value.trim()) found.reason = 'Give a reason. It is saved with the invoice.'
  if (issuing.value && days.value === null) found.dueOn = 'Choose a due date for the new invoice.'
  errors.value = found
  if (Object.keys(found).length) return

  saving.value = true
  try {
    const result = await cancelInvoice(props.invoiceId, {
      reason: reason.value.trim(),
      choice: choice.value,
      dueOn: issuing.value ? newDueOn.value! : undefined,
    })
    toast.success(props.reasonOnly
      ? `${props.number} cancelled`
      : issuing.value ? `${props.number} cancelled, ${result.newInvoiceNumber} issued` : `${props.number} and the subscription cancelled`)
    emit('cancelled', result)
    emit('close')
  }
  catch (failure) {
    errors.value = fieldErrors(failure)
    formError.value = pageError(failure, 'Couldn\'t cancel the invoice. Please try again.', fields)
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <Dialog :open="open" @update:open="value => { if (!value && !saving) emit('close') }">
    <DialogContent class="max-h-[94vh] gap-4 overflow-y-auto sm:max-w-[720px]" data-test="cancel-dialog">
      <DialogHeader class="pr-8">
        <DialogTitle>Cancel invoice</DialogTitle>
        <DialogDescription class="tabular-nums">{{ number }}</DialogDescription>
      </DialogHeader>

      <form v-scroll-to-error class="flex flex-col gap-4" novalidate @submit.prevent="submit">
        <template v-if="!reasonOnly">
        <RadioCardGroup id="cancel-choice" label="What should happen next?" :error="errors.choice">
          <RadioCard v-model="choice" name="cancel-choice" value="IssueNewInvoice" class="size-3.5!" title="Issue a new invoice" :disabled="!canReissue" data-test="choice-issue">
            {{ canReissue
              ? 'The subscription carries on. A new invoice with a new number replaces this one, for the same period and the same plan, price and extras.'
              : 'Only cash and bank transfer invoices can be replaced.' }}
          </RadioCard>
          <RadioCard v-model="choice" name="cancel-choice" value="CancelSubscription" class="size-3.5!" title="Cancel the subscription too" data-test="choice-subscription">
            {{ organizationName }} loses access and no new invoice is issued.
          </RadioCard>
        </RadioCardGroup>
        <div v-if="issuing && canReissue" class="flex flex-col gap-2 rounded-[10px] border border-dashed px-3.5 py-3" data-test="new-due-options">
          <PillGroup id="cancel-due" v-model="days" label="New due date" :options="options" :error="errors.dueOn" />
          <p class="m-0 text-[13px] text-muted-foreground tabular-nums">
            <template v-if="newDueOn">Due {{ formatDay(newDueOn) }}. </template>The latest date allowed is {{ formatDay(latestDueOn) }}, 7 days after the first due date.
          </p>
          <p v-if="alreadyAtLimit" class="m-0 text-[13px] text-muted-foreground">This invoice is already due on the latest date, so the new one keeps it.</p>
        </div>
        </template>

        <FormField id="cancel-reason" v-slot="field" label="Reason" :error="errors.reason">
          <Textarea v-model="reason" v-bind="field" maxlength="1000" placeholder="Why is this invoice being cancelled?" data-test="cancel-reason" />
        </FormField>
        
        <AppAlert v-if="reasonOnly" variant="info" title="This invoice becomes Cancelled and keeps its number." data-test="extras-cancel-effects">
          <ul class="m-0 list-disc pl-4 text-[13px] leading-relaxed">
            <li v-if="extrasText">The {{ extrasText }} on it are not added.</li>
            <li>The subscription carries on as it is, and new extras can be bought.</li>
            <li>The customer isn't emailed about it yet.</li>
          </ul>
        </AppAlert>
        <AppAlert v-else-if="issuing" variant="info" title="This invoice becomes Cancelled and keeps its number.">
          <ul class="m-0 list-disc pl-4 text-[13px] leading-relaxed" data-test="issue-effects">
            <li>The new invoice is issued today and is due on {{ formatDay(newDueOn) }}.</li>
            <li>The seller and payer details are taken from the company profile and the organization as they are now.</li>
            <li v-if="extrasText">The {{ extrasText }} move to the new invoice.</li>
            <li v-if="movesTrial">The trial now ends on {{ formatDay(newDueOn) }}.</li>
            <li>The customer isn't emailed about it yet.</li>
          </ul>
        </AppAlert>
        <AppAlert v-else variant="attention" title="This ends the subscription" data-test="subscription-warning">
          The subscription becomes Cancelled, stopped by admin, and any extras waiting on this invoice are cancelled with it. It can't be undone here. A cancelled organization gets a new subscription only through a restart, which is not built yet.
        </AppAlert>

        <AppAlert v-if="formError" variant="danger" :title="formError" />

      

        <div class="flex justify-end gap-2">
          <Button type="button" variant="outline" :disabled="saving" @click="emit('close')">Keep the invoice</Button>
          <Button type="submit" :disabled="saving" data-test="cancel-submit">
            {{ saving ? 'Cancelling…' : reasonOnly ? 'Cancel invoice' : issuing ? 'Cancel and issue new invoice' : 'Cancel invoice and subscription' }}
          </Button>
        </div>
      </form>
    </DialogContent>
  </Dialog>
</template>
