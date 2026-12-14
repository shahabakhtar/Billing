<script setup lang="ts">
import type { OrganizationInvoiceDetails } from '@/services/organizations'
import { Download } from '@lucide/vue'
import { ref, watch } from 'vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { saveBlob } from '@/lib/download'
import { pageError } from '@/lib/forms'
import { formatMoney } from '@/lib/format/money'
import { downloadOrganizationInvoicePdf, getOrganizationInvoice } from '@/services/organizations'
import { formatDay } from '../../organizationOptions'

/** One invoice exactly as it was issued, the same document as its PDF. View only; the PDF can be downloaded. */
const props = defineProps<{ organizationId: string, invoiceId: string | null }>()
const emit = defineEmits<{ close: [] }>()

const invoice = ref<OrganizationInvoiceDetails | null>(null)
const loading = ref(false)
const error = ref<string | null>(null)
const downloading = ref(false)
const downloadError = ref<string | null>(null)

async function load(id: string) {
  loading.value = true
  error.value = null
  downloadError.value = null
  invoice.value = null
  try {
    invoice.value = await getOrganizationInvoice(props.organizationId, id)
  }
  catch (failure) {
    error.value = pageError(failure, 'Couldn\'t load the invoice. Please try again.') ?? 'Couldn\'t load the invoice. Please try again.'
  }
  finally {
    loading.value = false
  }
}

async function download() {
  if (!invoice.value) return
  downloading.value = true
  downloadError.value = null
  try {
    saveBlob(await downloadOrganizationInvoicePdf(props.organizationId, invoice.value.id), `Invoice-${invoice.value.number}.pdf`)
  }
  catch (failure) {
    downloadError.value = pageError(failure, 'Couldn\'t download the PDF. Please try again.') ?? 'Couldn\'t download the PDF. Please try again.'
  }
  finally {
    downloading.value = false
  }
}

watch(() => props.invoiceId, (id) => {
  if (id) void load(id)
}, { immediate: true })

const money = (amount: number) => formatMoney(amount, invoice.value?.currency ?? '')
const period = (start?: string | null, last?: string | null) => start && last ? `${formatDay(start)} – ${formatDay(last)}` : ''
const stampClass: Record<string, string> = {
  Paid: 'border-emerald-700 text-emerald-700',
  Overdue: 'border-red-700 text-red-700',
}
</script>

<template>
  <Dialog :open="!!invoiceId" @update:open="open => { if (!open) emit('close') }">
    <DialogContent class="max-h-[94vh] gap-3 overflow-y-auto sm:max-w-3xl" data-test="invoice-dialog">
      <DialogHeader class="pr-8">
        <div class="flex flex-wrap items-center justify-between gap-3">
          <div class="flex flex-col gap-1">
            <DialogTitle>{{ invoice ? `Invoice ${invoice.number}` : 'Invoice' }}</DialogTitle>
            <DialogDescription>Issued invoices never change, even if the customer’s details do.</DialogDescription>
          </div>
          <Button v-if="invoice" variant="outline" size="sm" :disabled="downloading" data-test="invoice-download" @click="download">
            <Download aria-hidden="true" />{{ downloading ? 'Preparing…' : 'Download PDF' }}
          </Button>
        </div>
      </DialogHeader>

      <AppAlert v-if="downloadError" variant="danger" :title="downloadError" />

      <div v-if="loading" class="flex flex-col gap-3" role="status" aria-label="Loading the invoice">
        <Skeleton class="h-16 w-full" />
        <Skeleton class="h-48 w-full" />
      </div>
      <AppAlert v-else-if="error" variant="danger" :title="error">
        <template #action>
          <Button variant="outline" size="sm" @click="invoiceId && load(invoiceId)">Try again</Button>
        </template>
      </AppAlert>

      <article v-else-if="invoice" class="flex flex-col gap-6 rounded-lg border border-neutral-300 bg-white p-7 text-sm text-neutral-900 shadow-sm" data-test="invoice-sheet">
        <header class="flex flex-wrap items-start justify-between gap-4">
          <div class="flex flex-col gap-0.5">
            <span class="text-base font-bold">{{ invoice.sellerName || 'Our company' }}</span>
            <span v-if="invoice.sellerAddress" class="text-[13px] whitespace-pre-line text-neutral-600">{{ invoice.sellerAddress }}</span>
            <span v-if="invoice.sellerEmail" class="text-[13px] text-neutral-600">{{ invoice.sellerEmail }}</span>
          </div>
          <div class="flex flex-col items-end gap-1.5">
            <span class="text-2xl font-bold tracking-widest">INVOICE</span>
            <span class="text-[13px] font-medium tabular-nums">{{ invoice.number }}</span>
            <span :class="['rounded border-2 px-2 py-0.5 text-[11px] font-bold tracking-wider uppercase', stampClass[invoice.status] ?? 'border-neutral-700 text-neutral-700']" data-test="invoice-stamp">{{ invoice.statusLabel }}</span>
          </div>
        </header>

        <div class="grid gap-6 sm:grid-cols-2">
          <section class="flex flex-col gap-1">
            <h3 class="m-0 text-[11px] font-bold tracking-widest text-neutral-500">BILL TO</h3>
            <span class="font-semibold">{{ invoice.payerName }}</span>
            <span v-if="invoice.payerAddress" class="text-[13px] whitespace-pre-line text-neutral-600">{{ invoice.payerAddress }}</span>
            <span v-if="invoice.payerEmail" class="text-[13px] text-neutral-600">{{ invoice.payerEmail }}</span>
          </section>
          <section class="flex flex-col gap-1">
            <h3 class="m-0 text-[11px] font-bold tracking-widest text-neutral-500">INVOICE DETAILS</h3>
            <dl class="m-0 grid grid-cols-[auto_1fr] gap-x-4 gap-y-0.5 text-[13px]">
              <dt class="text-neutral-500">Issued</dt><dd class="m-0">{{ formatDay(invoice.issuedAt) }}</dd>
              <template v-if="invoice.paidAt"><dt class="text-neutral-500">Paid</dt><dd class="m-0">{{ formatDay(invoice.paidAt) }}</dd></template>
              <template v-else><dt class="text-neutral-500">Due</dt><dd class="m-0">{{ formatDay(invoice.dueOn) }}</dd></template>
              <dt class="text-neutral-500">Payable until</dt><dd class="m-0">{{ formatDay(invoice.payableUntil) }}</dd>
              <dt class="text-neutral-500">Kind</dt><dd class="m-0">{{ invoice.kindLabel }}</dd>
              <dt class="text-neutral-500">Pay with</dt><dd class="m-0">{{ invoice.payWith }}</dd>
            </dl>
          </section>
        </div>

        <dl class="m-0 grid gap-x-6 gap-y-2 rounded bg-neutral-100 px-4 py-3 text-[13px] sm:grid-cols-2" data-test="invoice-plan">
          <div class="flex gap-2"><dt class="w-24 shrink-0 text-neutral-500">Plan</dt><dd class="m-0 font-medium">{{ invoice.planName }}, {{ invoice.interval === 'Monthly' ? 'monthly' : 'yearly' }}</dd></div>
          <div class="flex gap-2"><dt class="w-24 shrink-0 text-neutral-500">Region</dt><dd class="m-0">{{ invoice.regionCode }}</dd></div>
          <div class="flex gap-2"><dt class="w-24 shrink-0 text-neutral-500">Applications</dt><dd class="m-0">{{ invoice.applications.join(', ') || '—' }}</dd></div>
          <div v-if="invoice.trialEndsAt" class="flex gap-2"><dt class="w-24 shrink-0 text-neutral-500">Trial</dt><dd class="m-0">{{ invoice.startedAt ? `${formatDay(invoice.startedAt)} – ` : 'Until ' }}{{ formatDay(invoice.trialEndsAt) }}</dd></div>
        </dl>

        <table class="w-full border-collapse text-[13px]">
          <thead>
            <tr class="border-b-2 border-neutral-800 text-left text-[11px] tracking-widest text-neutral-500">
              <th class="py-2 font-bold">DESCRIPTION</th>
              <th class="py-2 text-right font-bold">QTY</th>
              <th class="py-2 text-right font-bold">UNIT</th>
              <th class="py-2 text-right font-bold">AMOUNT</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="(line, index) in invoice.lines" :key="index" class="border-b border-neutral-200 align-top">
              <td class="py-2.5 pr-3">
                {{ line.description }}
                <span v-if="line.periodText" class="block text-xs text-neutral-500">{{ line.periodText }}</span>
              </td>
              <td class="py-2.5 text-right tabular-nums">{{ line.quantity }}</td>
              <td class="py-2.5 text-right tabular-nums">{{ money(line.unitAmount) }}</td>
              <td class="py-2.5 text-right tabular-nums">{{ money(line.lineTotal) }}</td>
            </tr>
          </tbody>
          <tfoot>
            <tr>
              <td colspan="3" class="pt-3 text-right font-bold">Total</td>
              <td class="pt-3 text-right font-bold tabular-nums" data-test="invoice-amount-due">{{ money(invoice.total) }}</td>
            </tr>
          </tfoot>
        </table>

        <section class="flex flex-col gap-1 border-t border-neutral-200 pt-4">
          <h3 class="m-0 text-[11px] font-bold tracking-widest text-neutral-500">{{ invoice.amountDue > 0 ? 'HOW TO PAY' : 'PAID' }}</h3>
          <p class="m-0 text-[13px]" data-test="invoice-how-to-pay">{{ invoice.amountDue > 0 ? invoice.howToPay : 'Nothing is owed on this invoice.' }}</p>
        </section>
        <p class="m-0 text-center text-xs text-neutral-500">{{ invoice.sellerName }}<template v-if="invoice.sellerAddress"> · {{ invoice.sellerAddress.replace(/\s*\n\s*/g, ', ') }}</template></p>
        <span class="sr-only">{{ period(invoice.periodStart, invoice.periodLastDay) }}</span>
      </article>
    </DialogContent>
  </Dialog>
</template>
