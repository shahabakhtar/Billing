<script setup lang="ts">
import type { PaymentOptions } from '@/services/invoices'
import { computed, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import { DatePicker } from '@/components/date'
import AppAlert from '@/components/feedback/AppAlert.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import FileField from '@/components/form/FileField.vue'
import FormField from '@/components/form/FormField.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { vScrollToError } from '@/directives/scrollToError'
import { fieldErrors, pageError } from '@/lib/forms'
import { formatMoney } from '@/lib/format/money'
import { getPaymentOptions, recordPayment } from '@/services/invoices'
import { formatDay } from '@/views/admin/organizations/organizationOptions'

/** Records that an invoice was paid in full, by cash or bank transfer. Open while `invoiceId` is set. */
const props = defineProps<{ invoiceId: string | null }>()
const emit = defineEmits<{ close: [], recorded: [] }>()

const MAX_RECEIPT_BYTES = 5 * 1024 * 1024
const RECEIPT_TOO_BIG = 'The file must be 5 MB or smaller.'
const fields = ['paymentDate', 'reference', 'notes', 'receipt']

const options = ref<PaymentOptions | null>(null)
const loadError = ref<string | null>(null)
const paymentDate = ref<string | null>(null)
const reference = ref('')
const notes = ref('')
const receipt = ref<File | null>(null)
const errors = ref<Record<string, string>>({})
const formError = ref<string | null>(null)
const saving = ref(false)
let latest = 0

async function load(id: string, date?: string) {
  const ticket = ++latest
  loadError.value = null
  try {
    const result = await getPaymentOptions(id, date)
    if (ticket !== latest) return
    options.value = result
    if (!date) paymentDate.value = result.paymentDate
  }
  catch (failure) {
    if (ticket !== latest) return
    loadError.value = pageError(failure, 'Couldn\'t load the invoice. Please try again.') ?? 'Couldn\'t load the invoice. Please try again.'
  }
}

watch(() => props.invoiceId, (id) => {
  latest++
  options.value = null
  paymentDate.value = null
  reference.value = ''
  notes.value = ''
  receipt.value = null
  errors.value = {}
  formError.value = null
  if (id) void load(id)
}, { immediate: true })

watch(paymentDate, (date) => {
  delete errors.value.paymentDate
  if (date && options.value && date !== options.value.paymentDate && props.invoiceId) void load(props.invoiceId, date)
})
watch(reference, () => delete errors.value.reference)
watch(receipt, (file) => {
  if (file && file.size > MAX_RECEIPT_BYTES) errors.value.receipt = RECEIPT_TOO_BIG
  else delete errors.value.receipt
})

const amount = computed(() => options.value ? formatMoney(options.value.amount, options.value.currency) : '')
const period = computed(() => options.value?.interval === 'Yearly' ? 'year' : 'month')

async function submit() {
  if (!props.invoiceId || saving.value) return
  formError.value = null
  const found: Record<string, string> = {}
  if (!paymentDate.value) found.paymentDate = 'Enter the payment date.'
  if (receipt.value && receipt.value.size > MAX_RECEIPT_BYTES) found.receipt = RECEIPT_TOO_BIG
  errors.value = found
  if (Object.keys(found).length) return

  saving.value = true
  try {
    await recordPayment(props.invoiceId, { paymentDate: paymentDate.value!, reference: reference.value, notes: notes.value, receipt: receipt.value })
    toast.success(`Payment recorded for ${options.value?.number}`)
    emit('recorded')
    emit('close')
  }
  catch (failure) {
    errors.value = fieldErrors(failure)
    formError.value = pageError(failure, 'Couldn\'t record the payment. Please try again.', fields)
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <Dialog :open="!!invoiceId" @update:open="open => { if (!open && !saving) emit('close') }">
    <DialogContent class="max-h-[94vh] gap-4 overflow-y-auto sm:max-w-[720px]" data-test="record-payment-dialog">
      <DialogHeader class="pr-8">
        <DialogTitle>Record payment</DialogTitle>
        <DialogDescription class="tabular-nums">{{ options?.number ?? 'Cash or bank transfer' }}</DialogDescription>
      </DialogHeader>

      <AppAlert v-if="loadError" variant="danger" :title="loadError">
        <template #action>
          <Button variant="outline" size="sm" @click="invoiceId && load(invoiceId)">Try again</Button>
        </template>
      </AppAlert>
      <div v-else-if="!options" class="flex flex-col gap-3" role="status" aria-label="Loading the invoice">
        <Skeleton class="h-14 w-full" />
        <Skeleton class="h-48 w-full" />
      </div>

      <form v-else v-scroll-to-error class="flex flex-col gap-4" novalidate @submit.prevent="submit">
        <div class="flex items-baseline justify-between gap-3 rounded-xl bg-muted px-4 py-3">
          <span class="text-[13px] text-muted-foreground">{{ options.organizationName }} owes, paid in full</span>
          <span class="text-xl font-semibold tabular-nums" data-test="payment-amount">{{ amount }}</span>
        </div>

        <div class="grid items-start gap-4 sm:grid-cols-2">
          <FormField id="payment-date" v-slot="field" label="Payment date" :error="errors.paymentDate" hint="The day the money was received.">
            <DatePicker v-model="paymentDate" v-bind="field" :min-date="options.earliestDate" :max-date="options.latestDate" :clearable="false" />
          </FormField>
          <FormField id="payment-reference" v-slot="field" label="Reference number" optional :error="errors.reference">
            <Input v-model="reference" v-bind="field" maxlength="200" placeholder="Transaction or deposit slip number" autocomplete="off" data-test="payment-reference" />
          </FormField>
          <FormField id="payment-notes" v-slot="field" class="sm:col-span-2" label="Notes" optional :error="errors.notes" hint="Only admins see them.">
            <Input v-model="notes" v-bind="field" maxlength="2000" data-test="payment-notes" />
          </FormField>
          <FormField id="payment-receipt" v-slot="field" class="sm:col-span-2" label="Receipt" optional :error="errors.receipt">
            <FileField v-model="receipt" v-bind="field" accept=".pdf,.jpg,.jpeg,.png" hint="PDF, JPG or PNG, up to 5 MB" />
          </FormField>
        </div>

        <AppAlert variant="info" title="Recording it marks the invoice Paid and can't be undone here.">
          <ul class="m-0 list-disc pl-4 text-[13px] leading-relaxed" data-test="payment-effects">
            <template v-if="options.kind === 'Extras'">
              <li>The {{ options.extras || 'extras' }} can be used from the payment date until the end of this period: {{ formatDay(options.periodStart) }} to {{ formatDay(options.periodLastDay) }}.</li>
              <li>The subscription and its dates stay as they are.</li>
            </template>
            <template v-else>
              <li>The subscription becomes Active{{ options.endsTrial ? ' and the trial ends' : '' }}.</li>
              <li>The first {{ period }} runs from the payment date: {{ formatDay(options.periodStart) }} to {{ formatDay(options.periodLastDay) }}.</li>
              <li v-if="options.extras">The {{ options.extras }} can be used.</li>
            </template>
            <li v-if="options.ownerName">{{ options.ownerName }} is emailed that the payment was received.</li>
          </ul>
        </AppAlert>

        <AppAlert v-if="formError" variant="danger" :title="formError" />

        <div class="flex justify-end gap-2">
          <Button type="button" variant="outline" :disabled="saving" @click="emit('close')">Cancel</Button>
          <Button type="submit" :disabled="saving" data-test="payment-submit">{{ saving ? 'Recording…' : 'Record payment' }}</Button>
        </div>
      </form>
    </DialogContent>
  </Dialog>
</template>
