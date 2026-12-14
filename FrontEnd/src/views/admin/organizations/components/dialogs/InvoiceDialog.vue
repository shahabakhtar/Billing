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
import { downloadOrganizationInvoicePdf, getOrganizationInvoice } from '@/services/organizations'
import InvoiceSheet from '@/views/admin/invoices/components/InvoiceSheet.vue'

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

      <InvoiceSheet v-else-if="invoice" :invoice="invoice" />
    </DialogContent>
  </Dialog>
</template>
