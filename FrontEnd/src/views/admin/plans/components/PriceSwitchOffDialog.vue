<script setup lang="ts">
import type { PriceSwitchOffImpact } from '@/services/plans'
import { LoaderCircle } from '@lucide/vue'
import { ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import ConfirmDialog from '@/components/feedback/ConfirmDialog.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import { getPriceSwitchOffImpact, switchPriceOff } from '@/services/plans'

/** Confirms switching one price off. Only warns: the admin decides. */
const props = defineProps<{ open: boolean, planId: string, priceId: string | null, label: string, rowVersion?: number }>()
const emit = defineEmits<{ done: [], cancel: [] }>()

const impact = ref<PriceSwitchOffImpact | null>(null)
const loading = ref(false)
const saving = ref(false)
const error = ref<string | null>(null)

watch(() => [props.open, props.priceId] as const, async ([open, id]) => {
  if (!open || !id) return
  impact.value = null
  error.value = null
  loading.value = true
  try {
    impact.value = await getPriceSwitchOffImpact(props.planId, id)
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Couldn\'t work out what this affects. Please try again.'
  }
  finally {
    loading.value = false
  }
}, { immediate: true })

async function confirm() {
  if (!props.priceId) return
  saving.value = true
  error.value = null
  try {
    await switchPriceOff(props.planId, props.priceId, props.rowVersion)
    toast.success(`${props.label} price switched off`)
    emit('done')
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Couldn\'t switch the price off. Please try again.'
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <ConfirmDialog
    :open="open"
    :title="`Switch off the ${label} price?`"
    description="New customers can't buy the plan at this price. You can switch it on again later."
    confirm-text="Switch off"
    danger
    :loading="saving"
    :error="error"
    @confirm="confirm"
    @cancel="emit('cancel')"
  >
    <div v-if="loading" class="flex justify-center py-3 text-muted-foreground">
      <LoaderCircle class="size-5 animate-spin" aria-label="Loading" />
    </div>
    <div v-else-if="impact" class="flex flex-col gap-2 text-sm" data-test="price-impact">
      <AppAlert
        v-if="impact.isLastActivePriceInDefaultRegion"
        variant="danger"
        title="This is the last active price in the default region. Customers outside every region, and renewals that fall back to the default region, will find no price, and those subscriptions end at their renewal."
      />
      <p>
        {{ impact.currentSubscriptionsOnThisPrice }} current {{ impact.currentSubscriptionsOnThisPrice === 1 ? 'subscription uses' : 'subscriptions use' }} this price, and
        {{ impact.currentSubscriptionsInRegion }} {{ impact.currentSubscriptionsInRegion === 1 ? 'is' : 'are' }} in this region.
        They keep running; at renewal they move to another active price in the region.
      </p>
    </div>
  </ConfirmDialog>
</template>
