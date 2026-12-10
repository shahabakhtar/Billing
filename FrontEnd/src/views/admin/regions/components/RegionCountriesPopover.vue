<script setup lang="ts">
import type { Country } from '@/services/regions'
import { ChevronDown, X } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import SearchInput from '@/components/data/SearchInput.vue'
import { Button } from '@/components/ui/button'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'

/** The countries cell: the first country, and a "+N" button that opens the full list with an in-browser filter. */
const props = defineProps<{ regionName: string, countries: Country[], canManage: boolean }>()
const emit = defineEmits<{ manage: [] }>()

const open = ref(false)
const filter = ref('')
watch(open, () => {
  filter.value = ''
})

const shown = computed(() => {
  const term = filter.value.trim().toLowerCase()
  return term
    ? props.countries.filter(country => country.name.toLowerCase().includes(term) || country.code.toLowerCase().includes(term))
    : props.countries
})
const title = computed(() => `${props.regionName} · ${props.countries.length} ${props.countries.length === 1 ? 'country' : 'countries'}`)

function manage() {
  open.value = false
  emit('manage')
}
</script>

<template>
  <span class="inline-flex items-center gap-2">
    <span>{{ countries[0]?.name }}</span>
    <Popover v-if="countries.length > 1" v-model:open="open">
      <PopoverTrigger as-child>
        <button
          type="button"
          class="inline-flex h-[26px] items-center gap-1 rounded-md border px-2 text-xs tabular-nums hover:bg-muted"
          :aria-label="`Show all ${countries.length} countries in ${regionName}`"
          data-test="countries-more"
        >
          +{{ countries.length - 1 }}
          <ChevronDown class="size-3" aria-hidden="true" />
        </button>
      </PopoverTrigger>
      <PopoverContent align="start" class="w-[300px] gap-0 p-0" :aria-label="`Countries in ${regionName}`">
        <div class="flex items-center justify-between px-3 pt-2.5 pb-2 text-[13px] font-semibold">
          <span>{{ title }}</span>
          <Button variant="ghost" size="icon-xs" aria-label="Close" @click="open = false">
            <X />
          </Button>
        </div>
        <div class="px-3 pb-2.5">
          <SearchInput v-model="filter" label="Filter countries" placeholder="Filter countries…" class="sm:w-full" />
        </div>
        <ul class="max-h-[216px] overflow-y-auto border-t py-1">
          <li v-for="country in shown" :key="country.code" class="flex items-center justify-between gap-2.5 px-3.5 py-2 text-sm">
            <span>{{ country.name }}</span>
            <span class="text-xs tracking-wide text-muted-foreground tabular-nums">{{ country.code }}</span>
          </li>
          <li v-if="shown.length === 0" class="px-3.5 py-2 text-[13px] text-muted-foreground">No country matches "{{ filter.trim() }}"</li>
        </ul>
        <div v-if="canManage" class="border-t p-1.5">
          <button type="button" class="h-9 w-full rounded-lg px-2 text-left text-[13px] font-medium hover:bg-muted" @click="manage">
            Add or remove countries
          </button>
        </div>
      </PopoverContent>
    </Popover>
  </span>
</template>
