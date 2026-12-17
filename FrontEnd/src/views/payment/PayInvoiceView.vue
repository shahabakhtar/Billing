<script setup lang="ts">
import { ref, onMounted } from 'vue'
import { useRoute } from 'vue-router'
import { getPublicInvoice, createCheckout } from '@/services/invoices'
import type { PublicInvoice } from '@/services/invoices'
import { formatDate } from '@/lib/date'
import { Button } from '@/components/ui/button'

const route = useRoute()
const invoiceId = route.params.invoiceId as string

const invoice = ref<PublicInvoice | null>(null)
const loading = ref(true)
const paying = ref(false)
const error = ref<string | null>(null)

onMounted(async () => {
  try {
    invoice.value = await getPublicInvoice(invoiceId)
  } catch {
    error.value = 'Invoice not found or no longer available.'
  } finally {
    loading.value = false
  }
})

async function pay() {
  if (!invoice.value) return
  paying.value = true
  try {
    const session = await createCheckout(invoiceId)
    window.location.href = session.checkoutUrl
  } catch {
    error.value = 'Could not start the payment. Please try again.'
    paying.value = false
  }
}
</script>

<template>
  <div class="min-h-screen bg-background flex items-center justify-center p-6">
    <div class="w-full max-w-md">
      <div v-if="loading" class="text-center text-muted-foreground py-16">Loading…</div>

      <div v-else-if="error" class="text-center text-destructive py-16">{{ error }}</div>

      <template v-else-if="invoice">
        <div class="border rounded-lg p-8 space-y-6">
          <div class="space-y-1">
            <p class="text-sm text-muted-foreground">Invoice for</p>
            <h1 class="text-xl font-semibold">{{ invoice.organizationName }}</h1>
          </div>

          <div class="border-t pt-6 space-y-3">
            <div class="flex justify-between text-sm">
              <span class="text-muted-foreground">Invoice</span>
              <span>{{ invoice.invoiceNumber }}</span>
            </div>
            <div class="flex justify-between text-sm">
              <span class="text-muted-foreground">Plan</span>
              <span>{{ invoice.planName }}</span>
            </div>
            <div class="flex justify-between text-sm">
              <span class="text-muted-foreground">Due</span>
              <span>{{ formatDate(invoice.dueOn) }}</span>
            </div>
          </div>

          <div class="border-t pt-6 flex justify-between items-baseline">
            <span class="text-sm text-muted-foreground">Total</span>
            <span class="text-2xl font-semibold">{{ invoice.amountFormatted }}</span>
          </div>

          <div v-if="invoice.isPaid" class="text-center text-sm text-muted-foreground py-2">
            This invoice has already been paid.
          </div>

          <Button v-else class="w-full" :disabled="paying" @click="pay">
            {{ paying ? 'Redirecting…' : 'Pay now' }}
          </Button>
        </div>
      </template>
    </div>
  </div>
</template>
