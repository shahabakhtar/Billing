<script setup lang="ts">
import type { BillingInterval, PlanPrice, PlanPrices } from '@/services/plans'
import { LoaderCircle } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import AppAlert from '@/components/feedback/AppAlert.vue'
import FormField from '@/components/form/FormField.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { findCurrency } from '@/lib/currencies'
import { formatMoney } from '@/lib/format'
import { fieldErrors, pageError } from '@/lib/forms'
import { addPlanPrice, changePlanPrice } from '@/services/plans'

/**
 * Changes a published plan's price (plan price and every extra together), or adds a price for a region and gateway
 * that has none. `price` set means change; otherwise add, starting at `regionId` and `gatewayId` when given.
 */
const props = defineProps<{
  open: boolean
  planId: string
  rowVersion?: number
  info: PlanPrices
  interval: BillingInterval
  price?: PlanPrice | null
  regionId?: string | null
  gatewayId?: string | null
}>()
const emit = defineEmits<{ done: [prices: PlanPrices], cancel: [] }>()

const regionChoice = ref('')
const gatewayChoice = ref('')
const amount = ref('')
const extras = ref<Record<string, string>>({})
const tried = ref(false)
const saving = ref(false)
const error = ref<string | null>(null)

const isChange = computed(() => !!props.price)
const takenGateways = (regionId: string) => new Set(props.info.prices
  .filter(price => price.regionId === regionId && !price.isReplaced)
  .map(price => price.gatewayId))
/** Regions that still have an enabled gateway without a price. */
const regionOptions = computed(() => props.info.regions.filter(region =>
  region.gateways.some(gateway => !takenGateways(region.id).has(gateway.id))))
const region = computed(() => isChange.value
  ? props.info.regions.find(item => item.id === props.price!.regionId)
  : props.info.regions.find(item => item.id === regionChoice.value))
const gatewayOptions = computed(() => region.value
  ? region.value.gateways.filter(gateway => !takenGateways(region.value!.id).has(gateway.id))
  : [])
const currency = computed(() => props.price?.currency ?? region.value?.currency ?? '')
const decimals = computed(() => findCurrency(currency.value)?.decimals ?? 2)

watch(() => props.open, (open) => {
  if (!open) return
  tried.value = false
  error.value = null
  if (props.price) {
    amount.value = String(props.price.amount)
    extras.value = Object.fromEntries(props.info.extraFeatures.map(feature => [
      feature.applicationFeatureId,
      String(props.price!.extras.find(extra => extra.applicationFeatureId === feature.applicationFeatureId)?.amount ?? ''),
    ]))
    return
  }
  regionChoice.value = props.regionId ?? regionOptions.value[0]?.id ?? ''
  gatewayChoice.value = props.gatewayId ?? ''
  amount.value = ''
  extras.value = Object.fromEntries(props.info.extraFeatures.map(feature => [feature.applicationFeatureId, '']))
}, { immediate: true })

watch(regionChoice, () => {
  if (!gatewayOptions.value.some(gateway => gateway.id === gatewayChoice.value))
    gatewayChoice.value = gatewayOptions.value[0]?.id ?? ''
})

function amountError(value: string) {
  if (value.trim() === '') return 'Enter an amount, 0 or more.'
  const number = Number(value)
  if (!Number.isFinite(number) || number < 0) return 'Enter a number, 0 or more.'
  const [, fraction = ''] = value.trim().split('.')
  if (fraction.length > decimals.value)
    return decimals.value === 0 ? `${currency.value} amounts are whole numbers.` : `Use up to ${decimals.value} decimal places.`
  return undefined
}

const errors = computed(() => {
  if (!tried.value) return {} as Record<string, string | undefined>
  const found: Record<string, string | undefined> = {}
  if (!isChange.value && !region.value) found.region = 'Choose a region.'
  if (!isChange.value && !gatewayChoice.value) found.gateway = 'Choose a gateway.'
  found.amount = amountError(amount.value)
  for (const feature of props.info.extraFeatures)
    found[feature.applicationFeatureId] = amountError(extras.value[feature.applicationFeatureId] ?? '')
  return found
})

const changed = computed(() => isChange.value && amount.value.trim() !== '' && Number(amount.value) !== props.price!.amount)

async function submit() {
  tried.value = true
  if (Object.values(errors.value).some(Boolean)) {
    document.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
    return
  }
  saving.value = true
  error.value = null
  const request = {
    amount: Number(amount.value),
    extras: props.info.extraFeatures.map(feature => ({
      applicationFeatureId: feature.applicationFeatureId,
      amount: Number(extras.value[feature.applicationFeatureId]),
    })),
    rowVersion: props.rowVersion,
  }
  try {
    const saved = props.price
      ? await changePlanPrice(props.planId, props.price.id, request)
      : await addPlanPrice(props.planId, { ...request, regionId: regionChoice.value, gatewayId: gatewayChoice.value })
    toast.success(props.price ? `${props.price.regionName} ${props.price.gatewayName} price changed` : 'Price added')
    emit('done', saved)
  }
  catch (failure) {
    error.value = fieldErrors(failure).rowVersion
      ? 'Someone else changed this plan. Close this and reload the page to see their changes.'
      : pageError(failure, 'Couldn\'t save the price. Please try again.')
  }
  finally {
    saving.value = false
  }
}

const selectClass = 'h-10 w-full rounded-lg border border-input bg-card px-3 text-sm outline-none focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/20 aria-invalid:border-2 aria-invalid:border-danger'
const moneyClass = (bad: boolean, highlight = false) => [
  'inline-flex h-9 w-44 shrink-0 items-center overflow-clip rounded-lg border bg-card focus-within:outline-2 focus-within:-outline-offset-1 focus-within:outline-foreground',
  bad ? 'border-danger' : highlight ? 'border-foreground' : 'border-input',
]
</script>

<template>
  <Dialog :open="open" @update:open="value => !value && !saving && emit('cancel')">
    <DialogContent class="sm:max-w-[520px]">
      <form class="flex flex-col gap-4" novalidate @submit.prevent="submit">
        <DialogHeader>
          <DialogTitle>{{ price ? `Change the ${price.gatewayName} price in ${price.regionName}` : 'Add a price' }}</DialogTitle>
          <DialogDescription>
            <template v-if="price">New subscriptions and renewals pay the new amounts. Running subscriptions keep what they pay until they renew.</template>
            <template v-else>It’s offered to new organizations and renewals in the region straight away. Only active regions and their enabled gateways are listed.</template>
          </DialogDescription>
        </DialogHeader>

        <div v-if="!price" class="flex flex-wrap gap-3">
          <FormField id="price-region" label="Region" :error="errors.region" class="min-w-44 flex-1" v-slot="field">
            <select v-model="regionChoice" v-bind="field" :class="selectClass" data-test="price-region">
              <option v-for="option in regionOptions" :key="option.id" :value="option.id">{{ option.name }} ({{ option.currency }})</option>
            </select>
          </FormField>
          <FormField id="price-gateway" label="Gateway" :error="errors.gateway" class="min-w-44 flex-1" v-slot="field">
            <select v-model="gatewayChoice" v-bind="field" :class="selectClass" data-test="price-gateway">
              <option v-for="option in gatewayOptions" :key="option.id" :value="option.id">{{ option.name }}</option>
            </select>
          </FormField>
        </div>

        <div class="flex flex-col">
          <div class="flex min-h-11 items-center justify-between gap-3 border-b pb-1.5 text-sm">
            <span class="flex flex-col gap-px font-medium">
              <label for="price-amount">Plan price</label>
              <span class="text-xs font-normal text-muted-foreground">{{ interval === 'Monthly' ? 'per month' : 'per year' }}</span>
            </span>
            <span class="flex flex-col items-end gap-0.5">
              <span :class="moneyClass(!!errors.amount, changed)">
                <span class="inline-flex h-full items-center border-r px-2 text-xs text-muted-foreground">{{ currency }}</span>
                <input
                  id="price-amount"
                  v-model="amount"
                  inputmode="decimal"
                  :aria-invalid="errors.amount ? 'true' : undefined"
                  :aria-describedby="errors.amount ? 'price-amount-error' : undefined"
                  class="h-full w-full min-w-0 border-0 bg-transparent px-2.5 text-right text-sm tabular-nums outline-0"
                  data-test="price-amount"
                >
              </span>
              <span v-if="errors.amount" id="price-amount-error" class="text-right text-xs text-danger">{{ errors.amount }}</span>
            </span>
          </div>

          <div v-for="feature in info.extraFeatures" :key="feature.applicationFeatureId" class="flex min-h-11 items-center justify-between gap-3 py-1 text-sm">
            <span class="flex flex-col gap-px">
              <label :for="`price-extra-${feature.applicationFeatureId}`">{{ feature.applicationName }}, extra {{ feature.featureName.toLowerCase() }}</label>
              <span class="text-xs text-muted-foreground">each, sold in packs of {{ feature.additionalQuantityStep }}</span>
            </span>
            <span class="flex flex-col items-end gap-0.5">
              <span :class="moneyClass(!!errors[feature.applicationFeatureId])">
                <span class="inline-flex h-full items-center border-r px-2 text-xs text-muted-foreground">{{ currency }}</span>
                <input
                  :id="`price-extra-${feature.applicationFeatureId}`"
                  v-model="extras[feature.applicationFeatureId]"
                  inputmode="decimal"
                  :aria-invalid="errors[feature.applicationFeatureId] ? 'true' : undefined"
                  :aria-describedby="errors[feature.applicationFeatureId] ? `price-extra-${feature.applicationFeatureId}-error` : undefined"
                  class="h-full w-full min-w-0 border-0 bg-transparent px-2.5 text-right text-sm tabular-nums outline-0"
                >
              </span>
              <span v-if="errors[feature.applicationFeatureId]" :id="`price-extra-${feature.applicationFeatureId}-error`" class="text-right text-xs text-danger">
                {{ errors[feature.applicationFeatureId] }}
              </span>
            </span>
          </div>
        </div>

        <p v-if="!price && info.extraFeatures.length" class="m-0 text-[13px] text-muted-foreground">Every feature that sells extras needs a price here. 0 gives them away.</p>
        <p v-if="changed" class="m-0 rounded-lg border border-dashed px-2.5 py-2 text-xs leading-normal text-muted-foreground">
          Saving replaces {{ formatMoney(price!.amount, currency) }} with {{ formatMoney(amount, currency) }} for new subscriptions and renewals.
          The old price stays in the history.
        </p>

        <AppAlert v-if="error" variant="danger" :title="error" />

        <DialogFooter>
          <Button type="button" variant="outline" :disabled="saving" @click="emit('cancel')">Cancel</Button>
          <Button type="submit" :disabled="saving" data-test="price-save">
            <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
            {{ price ? 'Save price' : 'Add price' }}
          </Button>
        </DialogFooter>
      </form>
    </DialogContent>
  </Dialog>
</template>
