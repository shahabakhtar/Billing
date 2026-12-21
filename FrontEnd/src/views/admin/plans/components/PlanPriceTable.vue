<script setup lang="ts">
import type { BillingInterval, PlanExtraFeature, PlanPrice } from '@/services/plans'
import { Ellipsis, Plus } from '@lucide/vue'
import { computed } from 'vue'
import LabelCapsule from '@/components/display/LabelCapsule.vue'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { formatDate } from '@/lib/date'
import { formatAmount, formatMoney } from '@/lib/format'

/** One region's prices as a table: a column per gateway, a row for the plan price and for each extra. */
const props = defineProps<{
  region: { name: string, currency: string, isDefault: boolean }
  /** The region's current prices (replaced rows left out). */
  prices: PlanPrice[]
  /** Every price row of the plan, to show what a changed price replaced. */
  allPrices: PlanPrice[]
  /** Gateways enabled in the region that have no price yet. */
  missing: { id: string, name: string }[]
  extraFeatures: PlanExtraFeature[]
  interval: BillingInterval
  /** Published: capsules show, and prices can be changed when `editable`. */
  published: boolean
  editable: boolean
  gatewayKinds: Record<string, string>
}>()

const emit = defineEmits<{ change: [price: PlanPrice], switchOff: [price: PlanPrice], switchOn: [price: PlanPrice], add: [gatewayId: string] }>()

const columns = computed(() => props.prices.length + props.missing.length)
const gridStyle = computed(() => ({ gridTemplateColumns: `minmax(200px, 1.4fr) repeat(${columns.value}, minmax(150px, 1fr))` }))
const activeCount = computed(() => props.prices.filter(price => price.isActive).length)

const rows = computed(() => [
  { key: 'plan', label: 'Plan price', sub: props.interval === 'Monthly' ? 'per month' : 'per year', main: true, amount: (price: PlanPrice) => price.amount },
  ...props.extraFeatures.map(feature => ({
    key: feature.applicationFeatureId,
    label: `${feature.applicationName}, extra ${feature.featureName.toLowerCase()}`,
    sub: feature.additionalQuantityStep > 1 ? `a pack of ${feature.additionalQuantityStep}` : 'each',
    main: false,
    amount: (price: PlanPrice) => price.extras.find(extra => extra.applicationFeatureId === feature.applicationFeatureId)?.amount,
  })),
])

const notes = computed(() => props.prices.flatMap((price) => {
  const old = price.replacedPriceId ? props.allPrices.find(row => row.id === price.replacedPriceId) : undefined
  return old
    ? [`${price.gatewayName}: earlier ${formatMoney(old.amount, props.region.currency)}, until ${formatDate(old.deactivatedAt ?? price.createdAt)}`]
    : []
}))

const cell = 'flex flex-col justify-center border-t px-4 py-2.5 text-right whitespace-nowrap'
</script>

<template>
  <div class="overflow-clip rounded-xl border" :data-test="`price-region-${region.name}`">
    <div class="flex flex-wrap items-center gap-2.5 border-b px-4 py-3">
      <span class="text-[15px] font-semibold">{{ region.name }}</span>
      <span class="text-[13px] text-muted-foreground tabular-nums">{{ region.currency }}</span>
      <LabelCapsule v-if="region.isDefault">Default</LabelCapsule>
      <span class="flex-1" />
      <span class="text-[13px] text-muted-foreground">
        {{ published ? `${activeCount} of ${prices.length} prices active` : `${prices.length} gateway ${prices.length === 1 ? 'price' : 'prices'}` }}, amounts in {{ region.currency }}
      </span>
    </div>

    <div class="overflow-x-auto">
      <div role="table" :aria-label="`Prices in ${region.name}, in ${region.currency}`" class="grid min-w-min text-sm" :style="gridStyle">
        <div role="row" class="contents">
          <div role="columnheader" class="px-4 py-3"><span class="sr-only">Price</span></div>
          <div v-for="price in prices" :key="price.id" role="columnheader" class="flex flex-col gap-0.5 border-l px-4 pt-3 pb-2.5">
            <div class="flex min-h-8 items-center justify-end gap-1.5">
              <span class="font-semibold">{{ price.gatewayName }}</span>
              <span class="flex-1" />
              <DropdownMenu v-if="editable">
                <DropdownMenuTrigger as-child>
                  <Button variant="ghost" size="icon-sm" :aria-label="`Actions for the ${price.gatewayName} price in ${region.name}`" :data-test="`price-menu-${region.name}-${price.gatewayName}`">
                    <Ellipsis />
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end" class="min-w-[220px]">
                  <DropdownMenuItem @select="emit('change', price)">Change price</DropdownMenuItem>
                  <DropdownMenuSeparator />
                  <DropdownMenuItem v-if="price.isActive" @select="emit('switchOff', price)">Switch off</DropdownMenuItem>
                  <DropdownMenuItem v-else @select="emit('switchOn', price)">Switch on</DropdownMenuItem>
                </DropdownMenuContent>
              </DropdownMenu>
            </div>
            <div class="flex items-center justify-end gap-2">
              <span class="text-xs text-muted-foreground">{{ gatewayKinds[price.gatewayId] ?? 'Online' }}</span>
              <StatusCapsule v-if="published" :on="price.isActive">{{ price.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
            </div>
          </div>
          <div v-for="gateway in missing" :key="gateway.id" role="columnheader" class="flex flex-col gap-0.5 border-l bg-hatched px-4 pt-3 pb-2.5 text-right text-muted-foreground">
            <div class="flex min-h-8 items-center justify-end font-semibold">{{ gateway.name }}</div>
            <span class="text-xs">No price yet</span>
          </div>
        </div>

        <div v-for="row in rows" :key="row.key" role="row" class="contents">
          <div role="rowheader" :class="['flex flex-col justify-center border-t px-4 py-2.5', row.main && 'font-medium']">
            {{ row.label }}<span class="text-xs font-normal text-muted-foreground">{{ row.sub }}</span>
          </div>
          <div
            v-for="price in prices"
            :key="price.id"
            role="cell"
            :class="[cell, 'border-l tabular-nums', row.main && 'text-base font-semibold', published && !price.isActive && 'text-muted-foreground']"
          >
            {{ row.amount(price) === undefined ? '—' : formatAmount(row.amount(price)!, region.currency) }}
          </div>
          <div v-for="gateway in missing" :key="gateway.id" role="cell" :class="[cell, 'border-l bg-hatched text-muted-foreground']">—</div>
        </div>

        <div v-if="editable && missing.length" role="row" class="contents">
          <div role="cell" class="border-t" />
          <div v-for="price in prices" :key="price.id" role="cell" class="border-t border-l" />
          <div v-for="gateway in missing" :key="gateway.id" role="cell" class="flex justify-end border-t border-l bg-hatched px-4 py-2.5">
            <Button variant="outline" size="sm" :data-test="`price-add-${region.name}-${gateway.name}`" @click="emit('add', gateway.id)">
              <Plus />Add price
            </Button>
          </div>
        </div>
      </div>
    </div>

    <p v-for="note in notes" :key="note" class="m-0 border-t px-4 py-2.5 text-xs text-muted-foreground">{{ note }}</p>
  </div>
</template>
