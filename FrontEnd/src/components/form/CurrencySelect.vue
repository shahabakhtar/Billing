<script setup lang="ts">
import type { CurrencyCode, CurrencyInfo } from '@/lib/currencies'
import { Check, ChevronsUpDown, Search } from '@lucide/vue'
import { computed, nextTick, ref, watch } from 'vue'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import FlagIcon from '@/components/display/FlagIcon.vue'
import { findCurrency, selectableCurrencies } from '@/lib/currencies'

/**
 * Picks one currency, with a search box (code or name) and each currency's flag. Lists the currencies that can be
 * billed in unless `options` says otherwise. Other attributes (`id`,
 * `aria-invalid`, `aria-describedby`) go to the button, so it works inside FormField.
 *
 *   <FormField id="currency" label="Currency" v-slot="field"><CurrencySelect v-model="currency" v-bind="field" /></FormField>
 */
defineOptions({ inheritAttrs: false })

const props = withDefaults(defineProps<{ options?: readonly CurrencyInfo[] }>(), { options: () => selectableCurrencies })
const model = defineModel<CurrencyCode>({ required: true })

const open = ref(false)
const search = ref('')
const active = ref(0)
const searchBox = ref<HTMLInputElement | null>(null)
const listId = `currency-list-${Math.random().toString(36).slice(2, 8)}`

const selected = computed(() => findCurrency(model.value))
const shown = computed(() => {
  const term = search.value.trim().toLowerCase()
  if (!term) return props.options
  // Codes that start with the term first ("ae" → AED), then names that contain it ("dirham").
  const byCode = props.options.filter(currency => currency.code.toLowerCase().startsWith(term))
  const byName = props.options.filter(currency => !byCode.includes(currency) && currency.name.toLowerCase().includes(term))
  return [...byCode, ...byName]
})

watch(open, async (isOpen) => {
  if (!isOpen) return
  search.value = ''
  active.value = Math.max(0, props.options.findIndex(currency => currency.code === model.value))
  await nextTick()
  searchBox.value?.focus()
  scrollToActive()
})
watch(search, () => {
  active.value = 0
})

function optionId(index: number) {
  return `${listId}-${index}`
}

function scrollToActive() {
  document.getElementById(optionId(active.value))?.scrollIntoView?.({ block: 'nearest' })
}

function move(step: number) {
  if (!shown.value.length) return
  active.value = (active.value + step + shown.value.length) % shown.value.length
  nextTick(scrollToActive)
}

function choose(code: CurrencyCode) {
  model.value = code
  open.value = false
}

function onKey(event: KeyboardEvent) {
  if (event.key === 'ArrowDown') { event.preventDefault(); move(1) }
  else if (event.key === 'ArrowUp') { event.preventDefault(); move(-1) }
  else if (event.key === 'Enter') {
    event.preventDefault()
    const currency = shown.value[active.value]
    if (currency) choose(currency.code)
  }
}
</script>

<template>
  <Popover v-model:open="open">
    <PopoverTrigger as-child>
      <button
        type="button"
        v-bind="$attrs"
        role="combobox"
        :aria-expanded="open"
        :aria-controls="listId"
        class="flex h-10 w-full items-center gap-2 rounded-lg border border-input bg-card px-3 text-left text-base outline-none transition-colors hover:border-c2 focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/20 aria-invalid:border-2 aria-invalid:border-danger md:text-sm"
      >
        <template v-if="selected">
          <FlagIcon :code="selected.flag" />
          <span class="font-medium tabular-nums">{{ selected.code }}</span>
          <span class="min-w-0 flex-1 truncate text-muted-foreground">{{ selected.name }}</span>
        </template>
        <span v-else class="flex-1 text-muted-foreground">Choose a currency</span>
        <ChevronsUpDown class="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
      </button>
    </PopoverTrigger>
    <PopoverContent align="start" class="w-(--reka-popover-trigger-width) min-w-[260px] gap-0 p-0">
      <label class="flex h-10 items-center gap-2 border-b px-3 text-muted-foreground">
        <Search class="size-[15px] shrink-0" aria-hidden="true" />
        <span class="sr-only">Search currencies</span>
        <input
          ref="searchBox"
          v-model="search"
          type="search"
          placeholder="Search code or name"
          class="h-full min-w-0 flex-1 bg-transparent text-sm text-foreground outline-none placeholder:text-muted-foreground"
          role="searchbox"
          :aria-controls="listId"
          :aria-activedescendant="shown.length ? optionId(active) : undefined"
          data-test="currency-search"
          @keydown="onKey"
        >
      </label>
      <ul :id="listId" role="listbox" aria-label="Currencies" class="max-h-[264px] overflow-y-auto p-1">
        <li
          v-for="(currency, index) in shown"
          :id="optionId(index)"
          :key="currency.code"
          role="option"
          :aria-selected="currency.code === model"
          :class="[
            'flex cursor-pointer items-center gap-2.5 rounded-md px-2.5 py-2 text-sm',
            index === active && 'bg-muted',
          ]"
          :data-test="`currency-${currency.code}`"
          @mouseenter="active = index"
          @click="choose(currency.code)"
        >
          <FlagIcon :code="currency.flag" />
          <span class="w-9 font-medium tabular-nums">{{ currency.code }}</span>
          <span class="min-w-0 flex-1 truncate">{{ currency.name }}</span>
          <Check v-if="currency.code === model" class="size-4 shrink-0" aria-hidden="true" />
        </li>
        <li v-if="shown.length === 0" class="px-2.5 py-2 text-[13px] text-muted-foreground">
          No currency matches "{{ search.trim() }}"
        </li>
      </ul>
    </PopoverContent>
  </Popover>
</template>
