<script setup lang="ts">
import type { ExtrasOptionFeature, ExtrasOptions } from '@/services/organizations'
import { Minus, Plus } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { toast } from 'vue-sonner'
import AppAlert from '@/components/feedback/AppAlert.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { vScrollToError } from '@/directives/scrollToError'
import { fieldErrors, pageError } from '@/lib/forms'
import { formatMoney } from '@/lib/format/money'
import { buyExtras, getExtrasOptions } from '@/services/organizations'
import { formatDay } from '../../organizationOptions'

/** Buys extra units for the rest of the current billing period, in whole packs. Open while `open` is true. */
const props = defineProps<{ open: boolean, organizationId: string, organizationName: string }>()
const emit = defineEmits<{ close: [], bought: [] }>()

const fields = ['extras']
const options = ref<ExtrasOptions | null>(null)
const loading = ref(false)
const loadError = ref<string | null>(null)
const quantities = ref<Record<string, number>>({})
const errors = ref<Record<string, string>>({})
const formError = ref<string | null>(null)
const saving = ref(false)

watch(() => props.open, async (open) => {
  if (!open) return
  options.value = null
  quantities.value = {}
  errors.value = {}
  formError.value = null
  await load()
}, { immediate: true })

async function load() {
  loading.value = true
  loadError.value = null
  try {
    options.value = await getExtrasOptions(props.organizationId)
  }
  catch (failure) {
    loadError.value = pageError(failure, 'Couldn\'t load what can be bought. Please try again.')
  }
  finally {
    loading.value = false
  }
}

const blocked = computed(() => !!options.value?.blockedMessage)
const currency = computed(() => options.value?.currency ?? '')
const quantity = (feature: ExtrasOptionFeature) => quantities.value[feature.applicationFeatureId] ?? 0
const step = (feature: ExtrasOptionFeature) => Math.max(1, feature.step)
const chosen = computed(() => options.value?.features.filter(feature => quantity(feature) > 0) ?? [])
// The price is for one pack of the step, and the quantity is always whole packs.
const amount = (feature: ExtrasOptionFeature) => (quantity(feature) / step(feature)) * feature.packAmount
const total = computed(() => chosen.value.reduce((sum, feature) => sum + amount(feature), 0))
const periodPercent = computed(() => {
  const value = options.value
  return value?.periodDays ? Math.round(((value.periodDays - value.daysLeft) / value.periodDays) * 100) : 0
})

function change(feature: ExtrasOptionFeature, by: number) {
  const next = Math.min(feature.moreAllowed, Math.max(0, quantity(feature) + by * step(feature)))
  quantities.value = { ...quantities.value, [feature.applicationFeatureId]: next }
  delete errors.value.extras
}

function usageText(feature: ExtrasOptionFeature) {
  if (feature.usage == null) return null
  return `${feature.usage} in use, limit ${feature.included + feature.held}`
}

async function submit() {
  if (saving.value || blocked.value) return
  formError.value = null
  errors.value = chosen.value.length ? {} : { extras: 'Choose at least one pack of extras to buy.' }
  if (errors.value.extras) return

  saving.value = true
  try {
    const result = await buyExtras(props.organizationId, chosen.value.map(feature => ({ applicationFeatureId: feature.applicationFeatureId, quantity: quantity(feature) })))
    toast.success(`${result.invoiceNumber} issued for ${formatMoney(result.total, result.currency)}`)
    emit('bought')
    emit('close')
  }
  catch (failure) {
    errors.value = fieldErrors(failure)
    formError.value = pageError(failure, 'Couldn\'t buy the extras. Please try again.', fields)
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <Dialog :open="open" @update:open="value => { if (!value && !saving) emit('close') }">
    <DialogContent class="max-h-[94vh] gap-4 overflow-y-auto sm:max-w-[720px]" data-test="buy-extras-dialog">
      <DialogHeader class="pr-8">
        <DialogTitle>Buy extras</DialogTitle>
        <DialogDescription>{{ organizationName }}, for the rest of the current billing period</DialogDescription>
      </DialogHeader>

      <div v-if="loading" class="flex flex-col gap-3" role="status" aria-label="Loading what can be bought">
        <Skeleton class="h-14 w-full rounded-xl" />
        <Skeleton class="h-32 w-full rounded-xl" />
      </div>

      <AppAlert v-else-if="loadError" variant="danger" :title="loadError">
        <template #action>
          <Button variant="outline" size="sm" @click="load">Try again</Button>
        </template>
      </AppAlert>

      <form v-else-if="options" v-scroll-to-error class="flex flex-col gap-4" novalidate @submit.prevent="submit">
        <AppAlert v-if="options.blockedMessage" variant="attention" :title="options.blockedMessage" data-test="extras-blocked">
          <RouterLink v-if="options.openInvoiceId" :to="{ name: 'invoice', params: { id: options.openInvoiceId } }" class="text-[13px] underline">
            View {{ options.openInvoiceNumber }}
          </RouterLink>
        </AppAlert>

        <div v-if="options.periodStart && options.periodLastDay" class="flex flex-col gap-2 rounded-xl bg-muted px-4 py-3" data-test="extras-period">
          <span class="flex flex-wrap items-baseline justify-between gap-2 text-sm">
            <span class="font-medium">{{ formatDay(options.periodStart) }} – {{ formatDay(options.periodLastDay) }}</span>
            <span class="text-[13px] text-muted-foreground tabular-nums">{{ options.daysLeft }} of {{ options.periodDays }} days left</span>
          </span>
          <div class="h-1.5 overflow-hidden rounded-full bg-background" role="progressbar" :aria-valuenow="periodPercent" aria-valuemin="0" aria-valuemax="100" aria-label="Billing period used">
            <div class="h-full rounded-full bg-foreground" :style="{ width: `${periodPercent}%` }" />
          </div>
        </div>

        <p v-if="!options.usageAvailable" class="m-0 text-[13px] text-muted-foreground" data-test="usage-unavailable">Company Suits did not answer, so its usage isn’t shown.</p>
        <p v-if="errors.extras" id="extras" aria-invalid="true" tabindex="-1" role="alert" class="m-0 text-[13px] text-danger" data-test="extras-error">{{ errors.extras }}</p>

        <p v-if="!options.features.length && !options.blockedMessage" class="m-0 rounded-xl border px-4 py-6 text-center text-sm text-muted-foreground" data-test="no-extras">
          This plan sells no extras.
        </p>
        <ul v-else-if="options.features.length" class="m-0 flex list-none flex-col divide-y rounded-xl border p-0">
          <li v-for="feature in options.features" :key="feature.applicationFeatureId" class="flex flex-wrap items-center gap-4 px-4 py-3.5" :data-test="`extra-${feature.applicationFeatureId}`">
            <span class="flex min-w-48 flex-1 flex-col gap-0.5">
              <span class="text-sm font-medium">{{ feature.applicationName }} {{ feature.label }}</span>
              <span class="text-[13px] text-muted-foreground">
                {{ feature.included }} in the plan<template v-if="feature.held"> + {{ feature.held }} extra</template>
                · up to {{ feature.moreAllowed }} more<template v-if="step(feature) > 1">, in packs of {{ step(feature) }}</template>
              </span>
              <span v-if="usageText(feature)" :class="['text-[13px]', feature.usage! > feature.included + feature.held ? 'text-warning-fg' : 'text-muted-foreground']" data-test="extra-usage">
                {{ usageText(feature) }}
              </span>
            </span>
            <div class="flex items-center gap-2">
              <Button type="button" variant="outline" size="icon-sm" :aria-label="`Fewer ${feature.label}`" :disabled="blocked || !quantity(feature)" data-test="extra-less" @click="change(feature, -1)">
                <Minus />
              </Button>
              <span class="w-12 text-center text-sm tabular-nums" aria-live="polite" data-test="extra-quantity">{{ quantity(feature) }}</span>
              <Button type="button" variant="outline" size="icon-sm" :aria-label="`More ${feature.label}`" :disabled="blocked || quantity(feature) + step(feature) > feature.moreAllowed" data-test="extra-more" @click="change(feature, 1)">
                <Plus />
              </Button>
              <span class="flex w-32 flex-col items-end">
                <span class="text-sm tabular-nums">{{ quantity(feature) ? formatMoney(amount(feature), currency) : '—' }}</span>
                <!-- <span class="text-xs text-muted-foreground tabular-nums">{{ formatMoney(feature.unitAmount, currency) }} each · {{ formatMoney(feature.fullUnitAmount, currency) }} a month</span>
               -->
              </span>
            </div>
          </li>
        </ul>

        <div v-if="options.features.length && !blocked" class="flex items-baseline justify-between gap-3 border-t pt-3">
          <span class="text-sm text-muted-foreground">Due today</span>
          <span class="text-xl font-semibold tabular-nums" data-test="extras-total">{{ formatMoney(total, currency) }}</span>
        </div>

        <AppAlert v-if="!blocked && options.features.length" variant="info" title="A separate extras invoice is issued today.">
          <ul class="m-0 list-disc pl-4 text-[13px] leading-relaxed">
            <li>It can be paid until tomorrow. If it isn't paid by then it expires, and nothing is added.</li>
            <li>The extras can be used from the day it is paid until the end of this period.</li>
            <li>From the next renewal they are billed at the full monthly price with the plan.</li>
            <li>The owner is emailed the invoice.</li>
          </ul>
        </AppAlert>

        <AppAlert v-if="formError" variant="danger" :title="formError" />

        <div class="flex justify-end gap-2">
          <Button type="button" variant="outline" :disabled="saving" @click="emit('close')">Close</Button>
          <Button v-if="!blocked" type="submit" :disabled="saving || !options.features.length" data-test="buy-extras-submit">
            {{ saving ? 'Issuing…' : 'Issue extras invoice' }}
          </Button>
        </div>
      </form>
    </DialogContent>
  </Dialog>
</template>
