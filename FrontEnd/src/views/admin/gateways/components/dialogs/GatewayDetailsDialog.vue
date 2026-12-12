<script setup lang="ts">
import type { GatewayDetails } from '@/services/gateways'
import { LoaderCircle } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { getGateway } from '@/services/gateways'
import RoleTile from '../../../roles/components/RoleTile.vue'
import { pageError } from '@/lib/forms'

/** View only: gateways are set up in code, so nothing here can be changed. */
const props = defineProps<{ gatewayId: string | null }>()
const emit = defineEmits<{ close: [] }>()

const gateway = ref<GatewayDetails | null>(null)
const loading = ref(false)
const error = ref<string | null>(null)

watch(() => props.gatewayId, async (id) => {
  if (!id) return
  gateway.value = null
  error.value = null
  loading.value = true
  try {
    gateway.value = await getGateway(id)
  }
  catch (failure) {
    error.value = pageError(failure, 'Couldn\'t load the gateway. Please try again.') ?? 'Couldn\'t load the gateway. Please try again.'
  }
  finally {
    loading.value = false
  }
}, { immediate: true })

const facts = computed(() => {
  const g = gateway.value
  if (!g) return []
  return [
    { label: 'Type', value: g.isCash ? 'Cash. An admin records the payment by hand. Every region offers it.' : 'Online. The customer pays on the gateway\'s checkout page.' },
    {
      label: 'Merchant of record',
      value: g.isMerchantOfRecord
        ? `Yes. ${g.name} sells to the customer and handles sales tax and VAT.`
        : (g.isCash ? 'No. We are the seller.' : 'No. We are the seller and handle sales tax ourselves.'),
    },
    { label: 'Recurring payments', value: g.supportsSubscriptions ? 'Supported' : 'Not supported' },
    { label: 'Per-seat pricing', value: g.supportsSeats ? 'Supported' : 'Not supported' },
  ]
})

const regionCount = computed(() => {
  const count = gateway.value?.regions.length ?? 0
  return count === 0 ? 'no region' : `${count} ${count === 1 ? 'region' : 'regions'}`
})
</script>

<template>
  <Dialog :open="!!gatewayId" @update:open="open => !open && emit('close')">
    <DialogContent class="sm:max-w-[560px]" :show-close-button="false">
      <div v-if="loading" class="flex justify-center py-10 text-muted-foreground">
        <LoaderCircle class="size-5 animate-spin" aria-label="Loading" />
        <DialogTitle class="sr-only">Gateway</DialogTitle>
      </div>

      <template v-else-if="gateway">
        <DialogHeader class="flex-row items-center gap-3 text-left">
          <RoleTile :name="gateway.name" />
          <div class="flex flex-1 flex-col gap-0.5">
            <DialogTitle class="text-lg">{{ gateway.name }}</DialogTitle>
            <DialogDescription class="text-[13px]">{{ gateway.code }}</DialogDescription>
          </div>
          <StatusCapsule :on="gateway.isActive">{{ gateway.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
        </DialogHeader>

        <dl class="grid grid-cols-[minmax(0,160px)_1fr] gap-x-4 gap-y-2.5 text-sm">
          <template v-for="fact in facts" :key="fact.label">
            <dt class="text-muted-foreground">{{ fact.label }}</dt>
            <dd>{{ fact.value }}</dd>
          </template>
        </dl>

        <div class="flex flex-col gap-2">
          <h3 class="text-sm font-semibold">Offered in {{ regionCount }}</h3>
          <ul v-if="gateway.regions.length" class="rounded-lg border border-line-soft" data-test="gateway-regions">
            <li v-for="region in gateway.regions" :key="region.regionId" class="flex items-center gap-2.5 px-3 py-2.5 text-sm [&+li]:border-t [&+li]:border-line-soft">
              <span class="flex-1">{{ region.name }}</span>
              <span class="inline-flex items-center gap-1.5 text-[13px] text-muted-foreground">
                <StatusDot :tone="region.isEnabled ? 'success' : 'neutral'" />
                {{ region.isEnabled ? 'Enabled' : 'Disabled' }}
              </span>
            </li>
          </ul>
          <p v-else class="text-[13px] text-muted-foreground">No region offers it yet. Attach it to a region on the Regions page.</p>
        </div>

        <p class="text-[13px] text-muted-foreground">Gateways are set up by developers. Nothing on this page can be changed.</p>
      </template>

      <template v-else>
        <DialogTitle class="sr-only">Gateway</DialogTitle>
        <AppAlert v-if="error" variant="danger" :title="error" />
      </template>

      <DialogFooter>
        <Button variant="outline" @click="emit('close')">Close</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
