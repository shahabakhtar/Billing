<script setup lang="ts">
import type { CancelInvoiceResult, InvoiceDetails } from '@/services/invoices'
import { ChevronLeft, Download, Ellipsis } from '@lucide/vue'
import { computed, ref, shallowRef, watch } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { toast } from 'vue-sonner'
import StatusBadge from '@/components/display/StatusBadge.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import ServerErrorState from '@/components/feedback/ServerErrorState.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import FileTile from '@/components/file/FileTile.vue'
import FileViewer from '@/components/file/FileViewer.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { formatDate } from '@/lib/date'
import { saveBlob } from '@/lib/download'
import { fileKind } from '@/lib/files'
import { pageError } from '@/lib/forms'
import { formatMoney } from '@/lib/format/money'
import { Permissions } from '@/lib/permissions'
import { downloadInvoicePdf, downloadPaymentReceipt, getInvoice, resendInvoiceEmail } from '@/services/invoices'
import { useAuthStore } from '@/stores/auth'
import { formatDay, invoiceStatus, subscriptionStatus } from '@/views/admin/organizations/organizationOptions'
import CancelInvoiceDialog from '../components/dialogs/CancelInvoiceDialog.vue'
import ExtendDueDateDialog from '../components/dialogs/ExtendDueDateDialog.vue'
import RecordPaymentDialog from '../components/dialogs/RecordPaymentDialog.vue'
import InvoiceSheet from '../components/InvoiceSheet.vue'

/** One invoice of any organization: the document, what is owed and how it was paid. */
const props = defineProps<{ id: string }>()
const auth = useAuthStore()
const router = useRouter()

const details = ref<InvoiceDetails | null>(null)
const loading = ref(true)
const loadError = ref<string | null>(null)
const downloadError = ref<string | null>(null)
const paying = ref<string | null>(null)
const receiptFile = shallowRef<Blob | null>(null)
const viewingReceipt = ref(false)
const extending = ref(false)
const cancelling = ref(false)
const emailing = ref(false)
const emailError = ref<string | null>(null)

async function load() {
  loading.value = true
  loadError.value = null
  downloadError.value = null
  receiptFile.value = null
  viewingReceipt.value = false
  try {
    details.value = await getInvoice(props.id)
    const receipt = details.value.payment?.receipt
    // An image is fetched straight away for its tile; anything else when it is opened.
    if (receipt && fileKind(receipt.fileName, receipt.contentType) === 'image') void loadReceipt()
  }
  catch (failure) {
    loadError.value = pageError(failure, 'Couldn\'t load the invoice. Please try again.') ?? 'Couldn\'t load the invoice. Please try again.'
  }
  finally {
    loading.value = false
  }
}
watch(() => props.id, load, { immediate: true })

const invoice = computed(() => details.value?.invoice ?? null)
const payment = computed(() => details.value?.payment ?? null)
const owed = computed(() => invoice.value?.status === 'Open' || invoice.value?.status === 'Overdue')
const canRecord = computed(() => owed.value && auth.can(Permissions.PaymentsRecord))
const dueDate = computed(() => details.value?.dueDate ?? null)
const canExtend = computed(() => !!dueDate.value?.canChange && auth.can(Permissions.InvoicesExtendDueDate))
const canCancel = computed(() => !!dueDate.value?.canCancel && auth.can(Permissions.InvoicesCreate))
const unpaid = computed(() => owed.value || invoice.value?.status === 'PartiallyPaid')
const lastEmail = computed(() => details.value?.lastEmail ?? null)
const canEmail = computed(() => unpaid.value && auth.can(Permissions.InvoicesCreate))
// One email of an invoice at a time: the server refuses another while one is still waiting to be sent.
const emailWaiting = computed(() => lastEmail.value?.status === 'Pending')
const hasMenu = computed(() => canEmail.value || canExtend.value || canCancel.value)
const lastEmailText = computed(() => {
  const email = lastEmail.value
  if (!email) return 'Not emailed yet.'
  const to = email.toName || email.toEmail
  if (email.status === 'Pending') return `Waiting to be sent to ${to}.`
  if (email.status === 'Failed') return `Couldn't be sent to ${to}: ${email.lastError || 'the email server refused it'}.`
  return `Emailed to ${to} on ${formatDate(email.sentAt ?? email.queuedAt)}.`
})
const isExtras = computed(() => invoice.value?.kind === 'Extras')
// The trial of a first invoice ends on its due date, so changing one moves the other.
const movesTrial = computed(() => invoice.value?.kind === 'First' && !!invoice.value.trialEndsAt && details.value?.subscriptionStatus === 'Trialing')
const extrasText = computed(() => invoice.value?.lines.filter(line => line.lineType === 'ExtraUnits').map(line => line.description).join(' and ') ?? '')

async function resendEmail() {
  emailing.value = true
  emailError.value = null
  try {
    const sent = await resendInvoiceEmail(props.id)
    toast.success(`${invoice.value!.number} emailed to ${sent.toEmail}`)
    await load()
  }
  catch (failure) {
    emailError.value = pageError(failure, 'Couldn\'t email the invoice. Please try again.')
  }
  finally {
    emailing.value = false
  }
}

async function invoiceCancelled(result: CancelInvoiceResult) {
  if (result.newInvoiceId) await router.push({ name: 'invoice', params: { id: result.newInvoiceId } })
  else await load()
}

const downloadFailed = (failure: unknown) => pageError(failure, 'Couldn\'t download the file. Please try again.') ?? 'Couldn\'t download the file. Please try again.'

async function downloadPdf() {
  downloadError.value = null
  try {
    saveBlob(await downloadInvoicePdf(props.id), `Invoice-${invoice.value!.number}.pdf`)
  }
  catch (failure) {
    downloadError.value = downloadFailed(failure)
  }
}

async function loadReceipt() {
  const id = props.id
  downloadError.value = null
  try {
    const file = await downloadPaymentReceipt(id)
    if (id === props.id) receiptFile.value = file
  }
  catch (failure) {
    downloadError.value = downloadFailed(failure)
  }
}

async function viewReceipt() {
  if (!receiptFile.value) await loadReceipt()
  viewingReceipt.value = !!receiptFile.value
}
</script>

<template>
  <div class="flex flex-col gap-5">
    <div v-if="loading" class="flex flex-col gap-4" role="status" aria-label="Loading the invoice">
      <Skeleton class="h-10 w-72" />
      <Skeleton class="h-96 w-full rounded-xl" />
    </div>

    <ServerErrorState v-else-if="loadError" :title="loadError" @retry="load" />

    <template v-else-if="details && invoice">
      <div>
        <RouterLink :to="{ name: 'invoices' }" class="mb-3 inline-flex items-center gap-1.5 text-[13px] text-muted-foreground hover:text-foreground">
          <ChevronLeft class="size-3.5" aria-hidden="true" />Invoices
        </RouterLink>
        <div class="flex flex-wrap items-center gap-4">
          <div class="flex min-w-0 flex-1 flex-col gap-2">
            <div class="flex flex-wrap items-center gap-2.5">
              <h1 class="m-0 text-2xl font-semibold tracking-tight tabular-nums">{{ invoice.number }}</h1>
              <StatusBadge :tone="invoiceStatus(invoice.status).tone" data-test="invoice-status">{{ invoiceStatus(invoice.status).label }}</StatusBadge>
            </div>
            <div class="flex flex-wrap gap-1.5 text-xs">
              <RouterLink :to="{ name: 'organization', params: { id: details.organizationId } }" class="inline-flex h-6 items-center gap-1 rounded-full border px-2.5 hover:border-foreground">
                Organization <span class="font-semibold">{{ details.organizationName }}</span>
              </RouterLink>
              <span class="inline-flex h-6 items-center rounded-full border px-2.5">{{ invoice.kindLabel }}</span>
              <span class="inline-flex h-6 items-center rounded-full border px-2.5">Issued {{ formatDay(invoice.issuedAt) }}</span>
            </div>
          </div>
          <div class="flex flex-wrap items-center gap-2" data-test="invoice-buttons">
            <Button variant="outline" data-test="download-pdf" @click="downloadPdf">
              <Download aria-hidden="true" />Download PDF
            </Button>
            <Button v-if="canRecord" data-test="record-payment" @click="paying = id">Record payment</Button>
            <DropdownMenu v-if="hasMenu">
              <DropdownMenuTrigger as-child>
                <Button variant="outline" size="icon" class="shrink-0" aria-label="More invoice actions" data-test="invoice-actions">
                  <Ellipsis aria-hidden="true" />
                </Button>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end" class="min-w-[220px]">
                <DropdownMenuItem v-if="canEmail" :disabled="emailing || emailWaiting" data-test="resend-email" @select="resendEmail">
                  <span class="flex flex-col"><span>{{ lastEmail ? 'Resend invoice email' : 'Send invoice email' }}</span><span v-if="emailWaiting" class="text-xs text-muted-foreground">An email of this invoice is still waiting to be sent</span></span>
                </DropdownMenuItem>
                <DropdownMenuItem v-if="canExtend" :disabled="dueDate!.isExtended" data-test="extend-due-date" @select="extending = true">
                  <span class="flex flex-col"><span>Extend due date</span><span v-if="dueDate!.isExtended" class="text-xs text-muted-foreground">This due date was already extended</span></span>
                </DropdownMenuItem>
                <template v-if="canCancel">
                  <DropdownMenuSeparator v-if="canEmail || canExtend" />
                  <DropdownMenuItem variant="destructive" data-test="cancel-invoice" @select="cancelling = true">
                    Cancel invoice
                  </DropdownMenuItem>
                </template>
              </DropdownMenuContent>
            </DropdownMenu>
          </div>
        </div>
      </div>

      <AppAlert v-if="dueDate?.replacesNumber" variant="info" data-test="replaces-notice">
        This invoice replaces {{ dueDate.replacesNumber }}, which was cancelled.
      </AppAlert>
      <AppAlert v-if="dueDate?.replacedByNumber" variant="info" data-test="replaced-notice">
        This invoice was cancelled and replaced by {{ dueDate.replacedByNumber }}.<template v-if="dueDate.cancelReason"> Reason: {{ dueDate.cancelReason }}</template>
      </AppAlert>
      <AppAlert v-else-if="invoice.status === 'Cancelled' && dueDate?.cancelReason" variant="info" data-test="cancel-notice">
        Cancelled. Reason: {{ dueDate.cancelReason }}
      </AppAlert>
      <AppAlert v-if="isExtras && invoice.status === 'Expired'" variant="info" data-test="extras-expired-notice">
        Not paid by {{ formatDay(invoice.payableUntil) }}, so it expired and the extras were never added. The subscription carried on.
      </AppAlert>
      <AppAlert v-if="isExtras && owed" variant="info" data-test="extras-notice">
        Extras for the rest of the current period. Once paid they can be used from the payment date; if it isn't paid by {{ formatDay(invoice.payableUntil) }}, it expires.
      </AppAlert>
      <AppAlert v-if="dueDate?.isExtended" variant="info" data-test="extended-notice">
        The due date was extended by {{ dueDate.extendedDays }} {{ dueDate.extendedDays === 1 ? 'day' : 'days' }}, from {{ formatDay(dueDate.originalDueOn) }}. Reason: {{ dueDate.extensionReason }}
      </AppAlert>

      <AppAlert v-if="downloadError" variant="danger" :title="downloadError" />
      <AppAlert v-if="emailError" variant="danger" :title="emailError" data-test="email-error" />

      <div class="grid items-start gap-5 xl:grid-cols-[minmax(0,1fr)_340px]">
        <InvoiceSheet :invoice="invoice" />

        <Card class="gap-4 p-5" data-test="payment-card">
          <div>
            <h2 class="m-0 text-base font-semibold">Payment</h2>
            <p v-if="payment" class="m-0 text-[13px] text-muted-foreground">Received in full.</p>
          </div>

          <template v-if="payment">
            <dl class="m-0 grid grid-cols-[110px_minmax(0,1fr)] gap-x-3 gap-y-2.5 text-sm">
              <dt class="text-muted-foreground">Amount</dt><dd class="m-0 tabular-nums">{{ formatMoney(payment.amount, payment.currency) }}</dd>
              <dt class="text-muted-foreground">Paid on</dt><dd class="m-0">{{ formatDay(payment.paidAt) }}</dd>
              <dt class="text-muted-foreground">Reference</dt><dd class="m-0 break-words">{{ payment.reference || '—' }}</dd>
              <dt class="text-muted-foreground">Notes</dt><dd class="m-0 break-words whitespace-pre-line">{{ payment.notes || '—' }}</dd>
              <dt class="text-muted-foreground">Recorded by</dt><dd class="m-0">{{ payment.recordedByName || '—' }}, {{ formatDate(payment.recordedAt) }}</dd>
            </dl>
            <template v-if="payment.receipt">
              <FileTile :name="payment.receipt.fileName" :size="payment.receipt.sizeBytes" :file="receiptFile" data-test="receipt" @open="viewReceipt" />
              <FileViewer :file="viewingReceipt ? receiptFile : null" :name="payment.receipt.fileName" @close="viewingReceipt = false" />
            </template>
          </template>

          <template v-else-if="owed">
            <div class="flex items-baseline justify-between gap-3 rounded-xl bg-muted px-4 py-3">
              <span class="text-[13px] text-muted-foreground">Amount due</span>
              <span class="text-xl font-semibold tabular-nums">{{ formatMoney(invoice.amountDue, invoice.currency) }}</span>
            </div>
            <dl class="m-0 grid grid-cols-[110px_minmax(0,1fr)] gap-x-3 gap-y-2.5 text-sm">
              <dt class="text-muted-foreground">Due</dt><dd class="m-0">{{ formatDay(invoice.dueOn) }}</dd>
              <dt class="text-muted-foreground">Payable until</dt><dd class="m-0">{{ formatDay(invoice.payableUntil) }}</dd>
              <dt class="text-muted-foreground">Subscription</dt><dd class="m-0">{{ subscriptionStatus(details.subscriptionStatus).label }}</dd>
              <dt class="text-muted-foreground">Email</dt><dd class="m-0 break-words" data-test="last-email">{{ lastEmailText }}</dd>
            </dl>
            <Button v-if="canRecord" @click="paying = id">Record payment</Button>
          </template>

          <p v-else class="m-0 text-sm text-muted-foreground">
            {{ invoice.status === 'Paid' ? 'Nothing had to be paid on this invoice.' : 'This invoice is no longer owed.' }}
          </p>
        </Card>
      </div>
    </template>

    <RecordPaymentDialog :invoice-id="paying" @close="paying = null" @recorded="load" />
    <template v-if="invoice && dueDate">
      <ExtendDueDateDialog
        :open="extending" :invoice-id="id" :number="invoice.number" :due-on="invoice.dueOn" :latest-due-on="dueDate.latestDueOn"
        :moves-trial="movesTrial" @close="extending = false" @extended="load"
      />
      <CancelInvoiceDialog
        :open="cancelling" :invoice-id="id" :number="invoice.number" :organization-name="details!.organizationName" :due-on="invoice.dueOn"
        :latest-due-on="dueDate.latestDueOn" :can-reissue="dueDate.canReissue" :moves-trial="movesTrial" :extras-text="extrasText"
        :reason-only="isExtras" @close="cancelling = false" @cancelled="invoiceCancelled"
      />
    </template>
  </div>
</template>
