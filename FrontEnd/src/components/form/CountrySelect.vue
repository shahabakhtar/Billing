<script setup lang="ts" generic="T extends { code: string, name: string }">
import { Check, ChevronsUpDown, Search, X } from '@lucide/vue'
import { computed, nextTick, ref, watch } from 'vue'
import FlagIcon from '@/components/display/FlagIcon.vue'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'

/**
 * Picks one country from a list, with a search box (code or name) and each country's flag. Other attributes
 * (`id`, `aria-invalid`, `aria-describedby`) go to the button, so it works inside FormField.
 *
 *   <FormField id="country" label="Country" v-slot="field"><CountrySelect v-model="code" :countries="countries" v-bind="field" /></FormField>
 */
defineOptions({ inheritAttrs: false })

const props = withDefaults(defineProps<{
  countries: readonly T[]
  placeholder?: string
  clearable?: boolean
  disabled?: boolean
}>(), { placeholder: 'Choose a country', clearable: false, disabled: false })
const model = defineModel<string>({ required: true })

const open = ref(false)
const search = ref('')
const active = ref(0)
const searchBox = ref<HTMLInputElement | null>(null)
const listId = `country-list-${Math.random().toString(36).slice(2, 8)}`

const selected = computed(() => props.countries.find(country => country.code === model.value))
const shown = computed(() => {
  const term = search.value.trim().toLowerCase()
  if (!term) return props.countries
  const byCode = props.countries.filter(country => country.code.toLowerCase() === term)
  const byName = props.countries.filter(country => !byCode.includes(country) && country.name.toLowerCase().includes(term))
  return [...byCode, ...byName]
})

watch(open, async (isOpen) => {
  if (!isOpen) return
  search.value = ''
  active.value = Math.max(0, props.countries.findIndex(country => country.code === model.value))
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

function choose(code: string) {
  model.value = code
  open.value = false
}

function onKey(event: KeyboardEvent) {
  if (event.key === 'ArrowDown') { event.preventDefault(); move(1) }
  else if (event.key === 'ArrowUp') { event.preventDefault(); move(-1) }
  else if (event.key === 'Enter') {
    event.preventDefault()
    const country = shown.value[active.value]
    if (country) choose(country.code)
  }
}
</script>

<template>
  <div class="relative">
    <Popover v-model:open="open">
      <PopoverTrigger as-child>
        <button
          type="button"
          v-bind="$attrs"
          role="combobox"
          :disabled="disabled"
          :aria-expanded="open"
          :aria-controls="listId"
          class="flex h-10 w-full items-center gap-2 rounded-lg border border-input bg-card px-3 text-left text-base outline-none transition-colors hover:border-c2 focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/20 disabled:cursor-not-allowed disabled:opacity-60 aria-invalid:border-2 aria-invalid:border-danger md:text-sm"
        >
          <template v-if="selected">
            <FlagIcon :code="selected.code" />
            <span class="w-6 text-xs text-muted-foreground tabular-nums">{{ selected.code }}</span>
            <span class="min-w-0 flex-1 truncate">{{ selected.name }}</span>
          </template>
          <span v-else class="flex-1 text-muted-foreground">{{ placeholder }}</span>
          <span v-if="clearable && selected && !disabled" class="size-4 shrink-0" aria-hidden="true" />
          <ChevronsUpDown class="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
        </button>
      </PopoverTrigger>
      <PopoverContent align="start" class="w-(--reka-popover-trigger-width) min-w-[280px] gap-0 p-0">
        <label class="flex h-10 items-center gap-2 border-b px-3 text-muted-foreground">
          <Search class="size-[15px] shrink-0" aria-hidden="true" />
          <span class="sr-only">Search countries</span>
          <input
            ref="searchBox"
            v-model="search"
            type="search"
            placeholder="Search country or code"
            class="h-full min-w-0 flex-1 bg-transparent text-sm text-foreground outline-none placeholder:text-muted-foreground"
            role="searchbox"
            :aria-controls="listId"
            :aria-activedescendant="shown.length ? optionId(active) : undefined"
            data-test="country-search"
            @keydown="onKey"
          >
        </label>
        <ul :id="listId" role="listbox" aria-label="Countries" class="max-h-[264px] overflow-y-auto p-1">
          <li
            v-for="(country, index) in shown"
            :id="optionId(index)"
            :key="country.code"
            role="option"
            :aria-selected="country.code === model"
            :class="['flex min-h-10 cursor-pointer items-center gap-2.5 rounded-md px-2.5 py-2 text-sm', index === active && 'bg-muted']"
            :data-test="`country-option-${country.code}`"
            @mouseenter="active = index"
            @click="choose(country.code)"
          >
            <FlagIcon :code="country.code" />
            <span class="w-6 text-xs text-muted-foreground tabular-nums">{{ country.code }}</span>
            <span class="min-w-0 flex-1 truncate">{{ country.name }}</span>
            <Check v-if="country.code === model" class="size-4 shrink-0" aria-hidden="true" />
          </li>
          <li v-if="shown.length === 0" class="px-2.5 py-2 text-[13px] text-muted-foreground">
            No country matches "{{ search.trim() }}"
          </li>
        </ul>
      </PopoverContent>
    </Popover>
    <button
      v-if="clearable && selected && !disabled"
      type="button"
      class="absolute top-1/2 right-9 inline-flex size-5 -translate-y-1/2 items-center justify-center rounded text-muted-foreground hover:text-foreground"
      :aria-label="`Clear ${selected.name}`"
      data-test="country-clear"
      @click="model = ''"
    >
      <X class="size-3.5" aria-hidden="true" />
    </button>
  </div>
</template>
