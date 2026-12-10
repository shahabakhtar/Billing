<script setup lang="ts">
import type { AvailabilityStatus } from '@/components/form/AvailabilityInput.vue'
import type { CurrencyCode } from '@/lib/currencies'
import type { RegionDetails } from '@/services/regions'
import { LoaderCircle } from '@lucide/vue'
import { computed, nextTick, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import AppAlert from '@/components/feedback/AppAlert.vue'
import AvailabilityInput from '@/components/form/AvailabilityInput.vue'
import CurrencySelect from '@/components/form/CurrencySelect.vue'
import FormField from '@/components/form/FormField.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { createRegion, getRegion, regionNameTaken, updateRegion } from '@/services/regions'

/** Creates a region, or edits one's name and currency when `regionId` is set. The currency locks once plans are priced in the region. */
const props = defineProps<{ open: boolean, regionId?: string | null }>()
const emit = defineEmits<{ saved: [region: RegionDetails], cancel: [] }>()

const editing = computed(() => !!props.regionId)
const region = ref<RegionDetails | null>(null)
const name = ref('')
const nameStatus = ref<AvailabilityStatus>('idle')
const currency = ref<CurrencyCode>('PKR')
const tried = ref(false)
const loading = ref(false)
const saving = ref(false)
const serverErrors = ref<{ name?: string, currency?: string }>({})
const error = ref<string | null>(null)

watch(() => [props.open, props.regionId] as const, async ([open, id]) => {
  if (!open) return
  region.value = null
  name.value = ''
  currency.value = 'PKR'
  tried.value = false
  serverErrors.value = {}
  error.value = null
  if (!id) return

  loading.value = true
  try {
    region.value = await getRegion(id)
    name.value = region.value.name
    currency.value = region.value.currency
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Couldn\'t load the region. Please try again.'
  }
  finally {
    loading.value = false
  }
}, { immediate: true })
watch(name, () => {
  serverErrors.value = { ...serverErrors.value, name: undefined }
})
watch(currency, () => {
  serverErrors.value = { ...serverErrors.value, currency: undefined }
})

const currencyLocked = computed(() => !!region.value?.hasPrices)
const nameError = computed(() => {
  const text = name.value.trim()
  if (serverErrors.value.name) return serverErrors.value.name
  if (nameStatus.value === 'taken') return `A region called ${text} already exists.`
  if (tried.value && !text) return 'Enter a region name.'
  return undefined
})
const currencyHint = computed(() => currencyLocked.value
  ? `Plans are already priced in ${region.value!.currency} in ${region.value!.name}, so the currency can't change. Create a new region for another currency.`
  : 'Prices in this region are entered in this currency. It can\'t be changed once a plan has a price here.')

function checkName(value: string) {
  return regionNameTaken(value, props.regionId ?? undefined).then(result => result.taken)
}

async function save() {
  tried.value = true
  if (nameError.value || nameStatus.value === 'checking') {
    await nextTick()
    document.getElementById('region-name')?.focus()
    return
  }
  saving.value = true
  error.value = null
  try {
    const saved = region.value
      ? await updateRegion(region.value.id, { name: name.value.trim(), currency: currency.value, isActive: region.value.isActive, isDefault: region.value.isDefault })
      : await createRegion({ name: name.value.trim(), currency: currency.value, isActive: true, isDefault: false })
    toast.success(region.value ? `Region ${saved.name} saved` : `Region ${saved.name} created`)
    emit('saved', saved)
  }
  catch (failure) {
    const keyed = (key: string) => failure instanceof ApiError
      ? failure.errors.find(item => String(item.key ?? '').toLowerCase() === key)?.message ?? undefined
      : undefined
    serverErrors.value = { name: keyed('name'), currency: keyed('currency') }
    if (!serverErrors.value.name && !serverErrors.value.currency)
      error.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <Dialog :open="open" @update:open="value => !value && !saving && emit('cancel')">
    <DialogContent class="sm:max-w-[480px]" :show-close-button="false">
      <form class="flex flex-col gap-4" novalidate @submit.prevent="save">
        <DialogHeader>
          <DialogTitle class="text-lg">{{ editing ? 'Edit region' : 'Create region' }}</DialogTitle>
          <DialogDescription>
            {{ editing
              ? 'The region code stays the same when you rename it.'
              : 'Cash is added to every new region. Add countries and online gateways after you create it.' }}
          </DialogDescription>
        </DialogHeader>

        <div v-if="loading" class="flex justify-center py-6 text-muted-foreground">
          <LoaderCircle class="size-5 animate-spin" aria-label="Loading" />
        </div>

        <template v-else-if="!editing || region">
          <FormField id="region-name" label="Region name" :error="nameError" v-slot="field">
            <AvailabilityInput
              v-model="name"
              v-model:status="nameStatus"
              v-bind="field"
              :check="checkName"
              maxlength="100"
              placeholder="For example, Gulf"
              autocomplete="off"
              data-test="region-name"
            />
          </FormField>

          <FormField id="region-currency" label="Currency" :error="serverErrors.currency" :hint="currencyHint" v-slot="field">
            <CurrencySelect v-model="currency" v-bind="field" :disabled="currencyLocked" data-test="region-currency" />
          </FormField>
        </template>

        <AppAlert v-if="error" variant="danger" :title="error" />

        <DialogFooter>
          <Button type="button" variant="outline" :disabled="saving" @click="emit('cancel')">Cancel</Button>
          <Button type="submit" :disabled="saving || loading || (editing && !region)" data-test="save-region">
            <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
            {{ editing ? 'Save changes' : 'Create region' }}
          </Button>
        </DialogFooter>
      </form>
    </DialogContent>
  </Dialog>
</template>
