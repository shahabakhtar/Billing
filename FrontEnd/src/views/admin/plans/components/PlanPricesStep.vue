<script setup lang="ts">
import type { Region, RegionGatewaySummary } from '@/services/regions'
import type { FormErrors, PlanForm, PriceForm } from '../planForm'
import { computed } from 'vue'
import LabelCapsule from '@/components/display/LabelCapsule.vue'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import { Button } from '@/components/ui/button'
import { formatDate } from '@/lib/date'
import { findCurrency } from '@/lib/currencies'
import { extraFeatures, fieldId, priceChanged } from '../planForm'

const props = defineProps<{ errors: FormErrors, regions: Region[], published: boolean, readonly: boolean, canSwitch: boolean }>()
const emit = defineEmits<{ switchOff: [price: PriceForm], switchOn: [price: PriceForm] }>()
const form = defineModel<PlanForm>('form', { required: true })

const extras = computed(() => extraFeatures(form.value))
const usable = (gateway: RegionGatewaySummary) => gateway.isEnabled && gateway.gatewayIsActive
const priceFor = (regionId: string, gatewayId: string) =>
  form.value.prices.find(price => price.regionId === regionId && price.gatewayId === gatewayId)

/** Active regions, plus any region a saved price is in, so nothing already priced is hidden. Default region first. */
const blocks = computed(() => props.regions
  .filter(region => region.isActive || form.value.prices.some(price => price.regionId === region.id))
  .sort((a, b) => Number(b.isDefault) - Number(a.isDefault))
  .map((region) => {
    const gateways = region.gateways.filter(gateway => usable(gateway) || priceFor(region.id, gateway.gatewayId))
    return {
      region,
      summary: gateways.length === 1 && gateways[0]!.isCash ? 'Cash only' : gateways.map(gateway => gateway.name).join(', '),
      priced: gateways.flatMap((gateway) => {
        const price = priceFor(region.id, gateway.gatewayId)
        return price ? [{ gateway, price }] : []
      }),
      missing: gateways.filter(gateway => usable(gateway) && !priceFor(region.id, gateway.gatewayId)),
    }
  }))

function money(amount: number | string, region: Region) {
  const decimals = findCurrency(region.currency)?.decimals ?? 2
  return `${region.currency} ${Number(amount).toLocaleString(undefined, { minimumFractionDigits: decimals, maximumFractionDigits: decimals })}`
}

function add(region: Region, gateway: RegionGatewaySummary) {
  form.value.prices.push({
    regionId: region.id,
    gatewayId: gateway.gatewayId,
    isActive: true,
    amount: '',
    extras: Object.fromEntries(extras.value.map(item => [item.feature.applicationFeatureId, ''])),
    earlier: [],
  })
}
function remove(price: PriceForm) {
  form.value.prices = form.value.prices.filter(item => item !== price)
}

const canRemove = (price: PriceForm) => !props.readonly && (!props.published || price.priceId === undefined)
const locked = (price: PriceForm) => props.readonly || (props.published && !price.isActive)
const lines = (region: Region, price: PriceForm) => [
  {
    id: fieldId.price(region.id, price.gatewayId),
    label: 'Plan price',
    sub: form.value.interval === 'Monthly' ? 'per month' : 'per year',
    main: true,
    changed: price.savedAmount !== undefined && Number(price.amount) !== Number(price.savedAmount),
    get: () => price.amount,
    set: (value: string) => { price.amount = value },
  },
  ...extras.value.map(({ applicationName, feature }) => ({
    id: fieldId.extra(region.id, price.gatewayId, feature.applicationFeatureId),
    label: `${applicationName}, extra ${feature.name.toLowerCase()}`,
    sub: `each, sold in packs of ${feature.step}${feature.unitLabel ? ` ${feature.unitLabel}` : ''}`,
    main: false,
    changed: price.savedExtras !== undefined
      && Number(price.extras[feature.applicationFeatureId] ?? '') !== Number(price.savedExtras[feature.applicationFeatureId] ?? NaN),
    get: () => price.extras[feature.applicationFeatureId] ?? '',
    set: (value: string) => { price.extras[feature.applicationFeatureId] = value },
  })),
]
const earlierText = (region: Region, price: PriceForm) => `Earlier: ${price.earlier
  .map(row => `${money(row.amount, region)}, until ${formatDate(row.deactivatedAt ?? row.createdAt)}`)
  .join('; ')}`
</script>

<template>
  <div class="flex flex-col gap-3.5">
    <p class="m-0 text-[13px] text-muted-foreground">
      One price for each gateway in a region, in the region’s currency, with a price for every extra. Regions and their
      gateways come from Regions. A renewal uses the region’s online gateway first, then Cash, then the default region.
      <template v-if="published">A changed amount is saved as a new price; the old one stays in the history.</template>
    </p>

    <EmptyState v-if="!blocks.length" title="No active regions" description="Create a region and attach gateways on the Regions page first." />

    <div v-for="block in blocks" :key="block.region.id" class="overflow-clip rounded-xl border" :data-test="`region-${block.region.name}`">
      <div class="flex flex-wrap items-center gap-2.5 border-b px-4 py-3">
        <span class="text-[15px] font-semibold">{{ block.region.name }}</span>
        <span class="text-[13px] text-muted-foreground tabular-nums">{{ block.region.currency }}</span>
        <LabelCapsule v-if="block.region.isDefault">Default</LabelCapsule>
        <StatusCapsule v-if="!block.region.isActive" :on="false">Region off</StatusCapsule>
        <span class="flex-1" />
        <span class="text-[13px] text-muted-foreground">{{ block.summary || 'No gateways enabled' }}</span>
      </div>

      <div v-if="block.priced.length" class="grid grid-cols-[repeat(auto-fit,minmax(340px,1fr))]">
        <div
          v-for="{ gateway, price } in block.priced"
          :key="gateway.gatewayId"
          class="-mt-px -ml-px flex flex-col gap-1.5 border-t border-l px-4 pt-3.5 pb-4"
        >
          <div class="flex min-h-8 flex-wrap items-center gap-2">
            <span class="text-sm font-semibold">{{ gateway.name }}</span>
            <span class="text-xs text-muted-foreground">{{ gateway.isCash ? 'Paid in person, recorded by an admin' : 'Online' }}</span>
            <StatusCapsule v-if="published && price.priceId" :on="price.isActive">{{ price.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
            <span class="flex-1" />
            <Button v-if="canRemove(price)" type="button" variant="ghost" size="sm" :data-test="`price-remove-${block.region.name}-${gateway.name}`" @click="remove(price)">Remove</Button>
            <template v-if="published && price.priceId && canSwitch">
              <Button v-if="price.isActive" type="button" variant="outline" size="sm" :data-test="`price-off-${block.region.name}-${gateway.name}`" @click="emit('switchOff', price)">Switch off</Button>
              <Button v-else type="button" variant="outline" size="sm" :data-test="`price-on-${block.region.name}-${gateway.name}`" @click="emit('switchOn', price)">Switch on</Button>
            </template>
          </div>

          <div
            v-for="line in lines(block.region, price)"
            :key="line.id"
            :class="['flex min-h-11 items-center justify-between gap-3 text-sm', line.main && 'mb-0.5 border-b pb-1.5']"
          >
            <span :class="['flex min-w-0 flex-col gap-px', line.main && 'font-medium']">
              <label :for="line.id">{{ line.label }}</label>
              <span class="text-xs font-normal text-muted-foreground">{{ line.sub }}</span>
            </span>
            <span class="flex flex-col items-end gap-0.5">
              <span
                :class="[
                  'inline-flex h-9 w-39 shrink-0 items-center overflow-clip rounded-lg border bg-card focus-within:outline-2 focus-within:-outline-offset-1 focus-within:outline-foreground',
                  errors[line.id] ? 'border-danger' : (published && line.changed ? 'border-foreground' : 'border-input'),
                  locked(price) && 'opacity-60',
                ]"
              >
                <span class="inline-flex h-full items-center border-r px-2 text-xs text-muted-foreground">{{ block.region.currency }}</span>
                <input
                  :id="line.id"
                  :value="line.get()"
                  inputmode="decimal"
                  :disabled="locked(price)"
                  :aria-invalid="errors[line.id] ? 'true' : undefined"
                  :aria-describedby="errors[line.id] ? `${line.id}-error` : undefined"
                  class="h-full w-full min-w-0 border-0 bg-transparent px-2.5 text-right text-sm tabular-nums outline-0"
                  :data-test="line.main ? `price-amount-${block.region.name}-${gateway.name}` : undefined"
                  @input="event => line.set((event.target as HTMLInputElement).value)"
                >
              </span>
              <span v-if="errors[line.id]" :id="`${line.id}-error`" class="text-right text-xs text-danger">{{ errors[line.id] }}</span>
            </span>
          </div>

          <div v-if="published && priceChanged(form, price)" class="rounded-lg border border-dashed px-2.5 py-2 text-xs leading-normal text-muted-foreground">
            Saving replaces {{ money(price.savedAmount ?? 0, block.region) }} with {{ money(price.amount || 0, block.region) }} for new subscriptions and renewals.
            Running subscriptions keep the old price until they renew.
          </div>
          <span v-if="price.earlier.length" class="text-xs text-muted-foreground">{{ earlierText(block.region, price) }}</span>
        </div>
      </div>

      <div
        v-for="(gateway, index) in block.missing"
        :key="gateway.gatewayId"
        :class="['flex flex-wrap items-center justify-between gap-3 px-4 py-3.5 text-sm text-muted-foreground', (block.priced.length || index > 0) && 'border-t']"
      >
        <span>No {{ gateway.name }} price. {{ gateway.isCash ? 'Customers here can’t pay in cash for this plan.' : 'Customers here can’t pay online for this plan.' }}</span>
        <Button v-if="!readonly" type="button" variant="outline" size="sm" :data-test="`price-add-${block.region.name}-${gateway.name}`" @click="add(block.region, gateway)">
          Add {{ gateway.name }} price
        </Button>
      </div>
    </div>
  </div>
</template>
