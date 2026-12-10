<script setup lang="ts">
import type { Country, CountryOption, RegionDetails } from '@/services/regions'
import { LoaderCircle } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { ApiError } from '@/api/errors'
import SearchInput from '@/components/data/SearchInput.vue'
import FlagIcon from '@/components/display/FlagIcon.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { addRegionCountry, getRegion, lookupAllCountries, moveRegionCountry, removeRegionCountry } from '@/services/regions'

const MAX_MATCHES = 8

const props = defineProps<{ open: boolean, regionId: string | null }>()
const emit = defineEmits<{ changed: [], close: [] }>()

const region = ref<RegionDetails | null>(null)
const world = ref<CountryOption[]>([])
const query = ref('')
const loading = ref(false)
const busyCode = ref<string | null>(null)
const error = ref<string | null>(null)
let dirty = false

watch(() => [props.open, props.regionId] as const, async ([open, id]) => {
  if (!open || !id) return
  region.value = null
  query.value = ''
  error.value = null
  dirty = false
  loading.value = true
  try {
    const [details, countries] = await Promise.all([getRegion(id), lookupAllCountries()])
    region.value = details
    world.value = countries.items
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Couldn\'t load the countries. Please try again.'
  }
  finally {
    loading.value = false
  }
}, { immediate: true })

// Searched in the browser: the whole country list is loaded once when the window opens.
const matches = computed(() => {
  const term = query.value.trim().toLowerCase()
  if (!term || !region.value) return []
  const here = region.value.id
  return world.value
    .filter(country => country.name.toLowerCase().includes(term) || country.code.toLowerCase() === term)
    .slice(0, MAX_MATCHES)
    .map(country => ({
      ...country,
      here: country.regionId === here,
      elsewhere: !!country.regionId && country.regionId !== here,
    }))
})

const heading = computed(() => {
  const count = region.value?.countries.length ?? 0
  return `${count} ${count === 1 ? 'country' : 'countries'} in ${region.value?.name ?? ''}`
})

function remember(code: string, regionId: string | null) {
  world.value = world.value.map(country => country.code === code
    ? { ...country, regionId, regionName: regionId ? region.value?.name ?? null : null }
    : country)
}

async function run(code: string, action: () => Promise<RegionDetails>, regionIdAfter: string | null) {
  busyCode.value = code
  error.value = null
  try {
    region.value = await action()
    remember(code, regionIdAfter)
    dirty = true
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
  }
  finally {
    busyCode.value = null
  }
}

function add(country: CountryOption & { elsewhere: boolean }) {
  const id = region.value!.id
  return run(country.code, () => country.elsewhere ? moveRegionCountry(id, country.code) : addRegionCountry(id, country.code), id)
}

function remove(country: Country) {
  const id = region.value!.id
  return run(country.code, () => removeRegionCountry(id, country.code), null)
}

function close() {
  if (dirty) emit('changed')
  emit('close')
}
</script>

<template>
  <Dialog :open="open" @update:open="open => !open && close()">
    <DialogContent class="sm:max-w-[560px]" :show-close-button="false">
      <DialogHeader>
        <DialogTitle class="text-lg">Countries in {{ region?.name ?? '…' }}</DialogTitle>
        <DialogDescription>
          A country belongs to one region. Moving a country changes its price from the next renewal or plan change; running subscriptions keep theirs.
        </DialogDescription>
      </DialogHeader>

      <div v-if="loading" class="flex justify-center py-8 text-muted-foreground">
        <LoaderCircle class="size-5 animate-spin" aria-label="Loading" />
      </div>

      <template v-else-if="region">
        <SearchInput v-model="query" label="Find a country to add" placeholder="Find a country to add" class="sm:w-full" data-test="country-search" />

        <ul v-if="query.trim()" class="max-h-[260px] overflow-y-auto rounded-lg border border-line-soft" aria-label="Countries found">
          <li v-for="country in matches" :key="country.code" class="flex min-h-11 items-center gap-2.5 px-3 py-2 text-sm [&+li]:border-t [&+li]:border-line-soft">
            <FlagIcon :code="country.code" />
            <span class="w-6 text-xs text-muted-foreground tabular-nums">{{ country.code }}</span>
            <span class="flex min-w-0 flex-1 flex-col">
              <span>{{ country.name }}</span>
              <span v-if="country.elsewhere" class="text-xs text-muted-foreground">In {{ country.regionName }}</span>
            </span>
            <span v-if="country.here" class="text-[13px] text-muted-foreground">Already here</span>
            <Button v-else size="sm" variant="outline" :disabled="busyCode !== null" :data-test="`add-${country.code}`" @click="add(country)">
              <LoaderCircle v-if="busyCode === country.code" class="animate-spin" aria-hidden="true" />
              {{ country.elsewhere ? 'Move here' : 'Add' }}
            </Button>
          </li>
          <li v-if="matches.length === 0" class="px-3 py-3 text-sm text-muted-foreground">No country matches "{{ query.trim() }}"</li>
        </ul>

        <div class="flex flex-col gap-2">
          <h3 class="text-sm font-semibold">{{ heading }}</h3>
          <ul v-if="region.countries.length" class="max-h-[260px] overflow-y-auto rounded-lg border border-line-soft" aria-label="Countries in the region">
            <li v-for="country in region.countries" :key="country.code" class="flex min-h-11 items-center gap-2.5 px-3 py-2 text-sm [&+li]:border-t [&+li]:border-line-soft">
              <FlagIcon :code="country.code" />
              <span class="w-6 text-xs text-muted-foreground tabular-nums">{{ country.code }}</span>
              <span class="flex-1">{{ country.name }}</span>
              <Button size="sm" variant="ghost" :disabled="busyCode !== null" :aria-label="`Remove ${country.name}`" :data-test="`remove-${country.code}`" @click="remove(country)">
                <LoaderCircle v-if="busyCode === country.code" class="animate-spin" aria-hidden="true" />
                Remove
              </Button>
            </li>
          </ul>
          <p v-else class="text-[13px] text-muted-foreground">
            {{ region.isDefault
              ? 'None added. As the default region, it already covers every country that isn\'t in another region.'
              : 'None yet. Find a country above to add it.' }}
          </p>
        </div>
      </template>

      <AppAlert v-if="error" variant="danger" :title="error" />

      <DialogFooter>
        <Button variant="outline" @click="close">Done</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
