<script setup lang="ts">
import type { OrganizationInvoiceDetails } from '@/services/organizations'
import { ref, watch } from 'vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import StatusBadge from '@/components/display/StatusBadge.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { pageError } from '@/lib/forms'
import { formatMoney } from '@/lib/format/money'
import { getOrganizationInvoice } from '@/services/organizations'
import { formatDay, invoiceKindLabels, invoiceStatus } from '../../organizationOptions'

/** One invoice exactly as it was issued, laid out like its PDF. View only. */
const props = defineProps<{ organizationId: string, invoiceId: string | null }>()
const emit = defineEmits<{ close: [] }>()

const invoice = ref<OrganizationInvoiceDetails | null>(null)
const loading = ref(false)
const error = ref<string | null>(null)

async function load(id: string) {
  loading.value = true
  error.value = null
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

watch(() => props.invoiceId, (id) => {
  if (id) void load(id)
}, { immediate: true })

const money = (amount: number) => formatMoney(amount, invoice.value?.currency ?? '')
const period = (start?: string | null, last?: string | null) => start && last ? `${formatDay(start)} – ${formatDay(last)}` : ''
</script>

<template>
  <Dialog :open="!!invoiceId" @update:open="open => { if (!open) emit('close') }">
    <DialogContent class="max-h-[92vh] overflow-y-auto sm:max-w-2xl" data-test="invoice-dialog">
      <DialogHeader>
        <DialogTitle>{{ invoice ? `Invoice ${invoice.number}` : 'Invoice' }}</DialogTitle>
        <DialogDescription>As it was issued. Invoices can’t be changed here.</DialogDescription>
      </DialogHeader>

      <div v-if="loading" class="flex flex-col gap-3" role="status" aria-label="Loading the invoice">
        <Skeleton class="h-16 w-full" />
        <Skeleton class="h-32 w-full" />
      </div>
      <AppAlert v-else-if="error" variant="danger" :title="error">
        <template #action>
          <Button variant="outline" size="sm" @click="invoiceId && load(invoiceId)">Try again</Button>
        </template>
      </AppAlert>

      <article v-else-if="invoice" class="flex flex-col gap-5 rounded-xl border p-5 text-sm">
        <header class="flex flex-wrap items-start justify-between gap-4">
          <div class="flex flex-col gap-0.5">
            <span class="font-semibold">{{ invoice.sellerName || 'Our company' }}</span>
            <span v-if="invoice.sellerAddress" class="text-[13px] whitespace-pre-line text-muted-foreground">{{ invoice.sellerAddress }}</span>
            <span v-if="invoice.sellerEmail" class="text-[13px] text-muted-foreground">{{ invoice.sellerEmail }}</span>
          </div>
          <div class="flex flex-col items-end gap-1.5">
            <span class="text-lg font-semibold tracking-tight tabular-nums">{{ invoice.number }}</span>
            <StatusBadge :tone="invoiceStatus(invoice.status).tone">{{ invoiceStatus(invoice.status).label }}</StatusBadge>
          </div>
        </header>

        <div class="grid gap-4 sm:grid-cols-2">
          <div class="flex flex-col gap-0.5">
            <span class="text-xs text-muted-foreground">Bill to</span>
            <span class="font-medium">{{ invoice.payerName }}</span>
            <span v-if="invoice.payerAddress" class="text-[13px] whitespace-pre-line text-muted-foreground">{{ invoice.payerAddress }}</span>
            <span v-if="invoice.payerEmail" class="text-[13px] text-muted-foreground">{{ invoice.payerEmail }}</span>
          </div>
          <dl class="m-0 grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-[13px]">
            <dt class="text-muted-foreground">Kind</dt><dd class="m-0">{{ invoiceKindLabels[invoice.kind] }}</dd>
            <dt class="text-muted-foreground">Issued</dt><dd class="m-0">{{ formatDay(invoice.issuedAt) }}</dd>
            <dt class="text-muted-foreground">Due</dt><dd class="m-0">{{ formatDay(invoice.dueOn) }}</dd>
            <dt class="text-muted-foreground">Payable until</dt><dd class="m-0">{{ formatDay(invoice.payableUntil) }}</dd>
            <template v-if="invoice.paidAt"><dt class="text-muted-foreground">Paid</dt><dd class="m-0">{{ formatDay(invoice.paidAt) }}</dd></template>
          </dl>
        </div>

        <div class="flex flex-wrap gap-x-5 gap-y-1 rounded-lg bg-muted px-3.5 py-2.5 text-[13px]">
          <span><span class="text-muted-foreground">Plan</span> {{ invoice.planName }}, {{ invoice.interval === 'Monthly' ? 'monthly' : 'yearly' }}</span>
          <span><span class="text-muted-foreground">Period</span> {{ period(invoice.periodStart, invoice.periodLastDay) }}</span>
          <span><span class="text-muted-foreground">Paid by</span> {{ invoice.gatewayName }}</span>
          <span v-if="invoice.trialEndsAt"><span class="text-muted-foreground">Trial until</span> {{ formatDay(invoice.trialEndsAt) }}</span>
        </div>

        <table class="w-full border-collapse text-[13px]">
          <thead>
            <tr class="border-b text-left text-xs text-muted-foreground">
              <th class="py-2 font-medium">Description</th>
              <th class="py-2 text-right font-medium">Qty</th>
              <th class="py-2 text-right font-medium">Unit</th>
              <th class="py-2 text-right font-medium">Amount</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="(line, index) in invoice.lines" :key="index" class="border-b align-top">
              <td class="py-2 pr-3">
                {{ line.description }}
                <span v-if="line.periodStart" class="block text-xs text-muted-foreground">{{ period(line.periodStart, line.periodLastDay) }}</span>
              </td>
              <td class="py-2 text-right tabular-nums">{{ line.quantity }}</td>
              <td class="py-2 text-right tabular-nums">{{ money(line.unitAmount) }}</td>
              <td class="py-2 text-right tabular-nums">{{ money(line.lineTotal) }}</td>
            </tr>
          </tbody>
          <tfoot>
            <tr>
              <td colspan="3" class="pt-3 text-right text-muted-foreground">Total</td>
              <td class="pt-3 text-right tabular-nums">{{ money(invoice.total) }}</td>
            </tr>
            <tr>
              <td colspan="3" class="pt-1 text-right font-semibold">Amount due</td>
              <td class="pt-1 text-right font-semibold tabular-nums" data-test="invoice-amount-due">{{ money(invoice.amountDue) }}</td>
            </tr>
          </tfoot>
        </table>

        <p v-if="invoice.amountDue > 0" class="m-0 text-[13px] text-muted-foreground">
          How to pay: {{ invoice.sellerEmail ? `contact us at ${invoice.sellerEmail}` : 'contact us' }} to pay by cash.
        </p>
      </article>

      <DialogFooter>
        <Button variant="outline" data-test="invoice-close" @click="emit('close')">Close</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
