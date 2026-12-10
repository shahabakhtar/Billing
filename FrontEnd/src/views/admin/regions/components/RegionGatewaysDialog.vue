<script setup lang="ts">
import type { StatusTone } from '@/components/display/status'
import type { Gateway } from '@/services/gateways'
import type { GatewayImpact, RegionDetails, RegionGateway } from '@/services/regions'
import { ChevronDown, ChevronUp, LoaderCircle } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { ApiError } from '@/api/errors'
import StatusDot from '@/components/display/StatusDot.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import ConfirmDialog from '@/components/feedback/ConfirmDialog.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import {
  attachRegionGateway,
  detachRegionGateway,
  getGatewayImpact,
  getRegion,
  listAllGateways,
  reorderRegionGateways,
  setRegionGatewayEnabled,
} from '@/services/regions'

const props = defineProps<{ open: boolean, regionId: string | null }>()
const emit = defineEmits<{ changed: [], close: [] }>()

const region = ref<RegionDetails | null>(null)
const gateways = ref<Gateway[]>([])
const loading = ref(false)
const busy = ref<string | null>(null)
const error = ref<string | null>(null)
let dirty = false

// The disable warning
const impact = ref<GatewayImpact | null>(null)
const disabling = ref(false)
const impactError = ref<string | null>(null)

watch(() => [props.open, props.regionId] as const, async ([open, id]) => {
  if (!open || !id) return
  region.value = null
  error.value = null
  impact.value = null
  dirty = false
  loading.value = true
  try {
    const [details, all] = await Promise.all([getRegion(id), listAllGateways()])
    region.value = details
    gateways.value = all
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Couldn\'t load the gateways. Please try again.'
  }
  finally {
    loading.value = false
  }
}, { immediate: true })

const attached = computed(() => region.value?.gateways ?? [])
const free = computed(() => gateways.value.filter(gateway => !attached.value.some(link => link.gatewayId === gateway.id)))

function note(link: RegionGateway) {
  if (link.isCash) return 'Recorded by an admin'
  if (!link.gatewayIsActive) return 'Switched off in code. Customers aren\'t offered it.'
  if (link.priceCount > 0)
    return `Used by ${link.priceCount} plan ${link.priceCount === 1 ? 'price' : 'prices'} here. It can be disabled but not removed.`
  return 'Online'
}

async function run(key: string, action: () => Promise<RegionDetails>) {
  busy.value = key
  error.value = null
  try {
    region.value = await action()
    dirty = true
    return true
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
    return false
  }
  finally {
    busy.value = null
  }
}

function move(index: number, step: -1 | 1) {
  const ids = attached.value.map(link => link.gatewayId)
  const [moved] = ids.splice(index, 1)
  ids.splice(index + step, 0, moved!)
  return run(`order-${moved}`, () => reorderRegionGateways(region.value!.id, ids))
}

async function toggle(link: RegionGateway) {
  if (!link.isEnabled)
    return run(`toggle-${link.gatewayId}`, () => setRegionGatewayEnabled(region.value!.id, link.gatewayId, true))

  busy.value = `toggle-${link.gatewayId}`
  error.value = null
  impactError.value = null
  try {
    impact.value = await getGatewayImpact(region.value!.id, link.gatewayId)
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
  }
  finally {
    busy.value = null
  }
}

async function confirmDisable() {
  if (!impact.value) return
  disabling.value = true
  impactError.value = null
  try {
    region.value = await setRegionGatewayEnabled(region.value!.id, impact.value.gatewayId, false)
    dirty = true
    impact.value = null
  }
  catch (failure) {
    impactError.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
  }
  finally {
    disabling.value = false
  }
}

const impactLines = computed<{ tone: StatusTone, text: string }[]>(() => {
  const current = impact.value
  if (!current) return []
  const plural = (count: number, one: string, many: string) => `${count} ${count === 1 ? one : many}`
  const lines: { tone: StatusTone, text: string }[] = [
    { tone: 'info', text: `${plural(current.paymentsInProgress, 'payment is', 'payments are')} in progress on ${current.gatewayName} in this region. They will still complete.` },
    { tone: 'warning', text: `${plural(current.unpaidInvoices, 'invoice', 'invoices')} in this region ${current.unpaidInvoices === 1 ? 'is' : 'are'} unpaid.` },
    { tone: 'warning', text: `${plural(current.renewalsDueSoon, 'renewal is', 'renewals are')} due in the next ${current.renewalsWindowDays} days.` },
  ]
  if (current.isLastOnlineGateway)
    lines.push({ tone: 'danger', text: 'This is the region\'s last online gateway. Customers will only be able to pay in cash.' })
  return lines
})

function close() {
  if (dirty) emit('changed')
  emit('close')
}
</script>

<template>
  <Dialog :open="open && !impact" @update:open="value => !value && !impact && close()">
    <DialogContent class="sm:max-w-[600px]" :show-close-button="false">
      <DialogHeader>
        <DialogTitle class="text-lg">Gateways in {{ region?.name ?? '…' }}</DialogTitle>
        <DialogDescription>Customers see the enabled gateways in this order at checkout.</DialogDescription>
      </DialogHeader>

      <div v-if="loading" class="flex justify-center py-8 text-muted-foreground">
        <LoaderCircle class="size-5 animate-spin" aria-label="Loading" />
      </div>

      <template v-else-if="region">
        <ul class="rounded-lg border border-line-soft" aria-label="Gateways in the region">
          <li
            v-for="(link, index) in attached"
            :key="link.gatewayId"
            class="flex min-h-11 flex-wrap items-center gap-2.5 px-3 py-2 text-sm [&+li]:border-t [&+li]:border-line-soft"
            :data-test="`gateway-${link.code}`"
          >
            <span class="flex flex-col">
              <Button variant="ghost" size="icon-xs" class="h-5" :disabled="index === 0 || busy !== null" :aria-label="`Move ${link.name} up`" @click="move(index, -1)">
                <ChevronUp />
              </Button>
              <Button variant="ghost" size="icon-xs" class="h-5" :disabled="index === attached.length - 1 || busy !== null" :aria-label="`Move ${link.name} down`" @click="move(index, 1)">
                <ChevronDown />
              </Button>
            </span>
            <span class="flex min-w-[160px] flex-1 flex-col gap-0.5">
              <span class="font-medium">{{ link.name }}</span>
              <span class="text-xs text-muted-foreground">{{ note(link) }}</span>
            </span>
            <span class="inline-flex min-w-20 items-center gap-1.5 text-[13px]">
              <StatusDot :tone="link.isEnabled ? 'success' : 'neutral'" />
              {{ link.isEnabled ? 'Enabled' : 'Disabled' }}
            </span>
            <span v-if="link.isCash" class="w-[150px] text-right text-[13px] text-muted-foreground">Always on</span>
            <span v-else class="inline-flex w-[150px] justify-end gap-1.5">
              <Button size="sm" variant="outline" :disabled="busy !== null" :data-test="`toggle-${link.code}`" @click="toggle(link)">
                <LoaderCircle v-if="busy === `toggle-${link.gatewayId}`" class="animate-spin" aria-hidden="true" />
                {{ link.isEnabled ? 'Disable' : 'Enable' }}
              </Button>
              <Button
                size="sm"
                variant="ghost"
                :disabled="busy !== null || link.priceCount > 0"
                :title="link.priceCount > 0 ? 'Used by plan prices: disable it instead' : undefined"
                :aria-label="`Remove ${link.name}`"
                :data-test="`remove-${link.code}`"
                @click="run(`remove-${link.gatewayId}`, () => detachRegionGateway(region!.id, link.gatewayId))"
              >
                Remove
              </Button>
            </span>
          </li>
        </ul>

        <div v-if="free.length" class="flex flex-col gap-2">
          <h3 class="text-sm font-semibold">Add a gateway</h3>
          <ul class="rounded-lg border border-line-soft" aria-label="Gateways not in the region">
            <li v-for="gateway in free" :key="gateway.id" class="flex min-h-11 items-center gap-2.5 px-3 py-2 text-sm [&+li]:border-t [&+li]:border-line-soft">
              <span class="flex flex-1 flex-col gap-0.5">
                <span>{{ gateway.name }}</span>
                <span class="text-xs text-muted-foreground">{{ gateway.isActive ? 'Online' : 'Switched off in code. It can\'t be added.' }}</span>
              </span>
              <Button
                size="sm"
                variant="outline"
                :disabled="busy !== null || !gateway.isActive"
                :data-test="`attach-${gateway.code}`"
                @click="run(`attach-${gateway.id}`, () => attachRegionGateway(region!.id, gateway.id))"
              >
                <LoaderCircle v-if="busy === `attach-${gateway.id}`" class="animate-spin" aria-hidden="true" />
                Add
              </Button>
            </li>
          </ul>
        </div>
      </template>

      <AppAlert v-if="error" variant="danger" :title="error" />

      <DialogFooter>
        <Button variant="outline" @click="close">Done</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>

  <ConfirmDialog
    :open="!!impact"
    :title="`Disable ${impact?.gatewayName} in ${region?.name}?`"
    :description="`Customers in ${region?.name} won't be offered ${impact?.gatewayName} at checkout. Payments already started on it still complete.`"
    :confirm-text="`Disable ${impact?.gatewayName}`"
    cancel-text="Keep enabled"
    :loading="disabling"
    :error="impactError"
    @confirm="confirmDisable"
    @cancel="impact = null"
  >
    <ul class="flex flex-col gap-2.5 text-sm" data-test="disable-impact">
      <li v-for="line in impactLines" :key="line.text" class="flex items-start gap-2.5">
        <StatusDot :tone="line.tone" class="mt-1.5" />
        <span>{{ line.text }}</span>
      </li>
    </ul>
  </ConfirmDialog>
</template>
