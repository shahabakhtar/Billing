<script setup lang="ts" generic="T extends { code: string, name: string }">
import { Search, X } from '@lucide/vue'
import { computed, ref } from 'vue'
import { Input } from '@/components/ui/input'
import FieldError from './FieldError.vue'

/**
 * Picks one country from a list held in the browser: a search box with matching pills, a few suggested pills
 * before anything is typed, and the chosen country with a Change button. The value is the country code.
 * When invalid, the search box (or the chosen country) carries `aria-invalid` and turns red.
 *
 *   <CountryPicker id="org-country" v-model="form.countryCode" label="Country" :countries="countries"
 *     :suggested="countries.filter(country => country.regionId)" suggested-label="Countries with their own region"
 *     :detail="country => country.regionName ?? ''" :error="errors.country" />
 */
const props = withDefaults(defineProps<{
  id: string
  label: string
  countries: T[]
  error?: string
  /** A problem loading the countries, shown under the picker. */
  loadError?: string | null
  optional?: boolean
  disabled?: boolean
  /** Shown as pills before anything is typed; at most `suggestedCount` of them. */
  suggested?: T[]
  suggestedLabel?: string
  suggestedCount?: number
  /** A second line under the chosen country, such as its region. */
  detail?: (country: T) => string
  /** The most matching pills shown while typing. */
  maxMatches?: number
}>(), { suggested: () => [], suggestedLabel: 'Suggested', suggestedCount: 8, maxMatches: 12, detail: undefined, error: undefined, loadError: null })

const model = defineModel<string>({ required: true })

const search = ref('')
const errorId = computed(() => `${props.id}-error`)
const chosen = computed(() => props.countries.find(country => country.code === model.value) ?? null)
const quick = computed(() => props.suggested.slice(0, props.suggestedCount))
const matches = computed(() => {
  const term = search.value.trim().toLowerCase()
  if (!term) return []
  return props.countries
    .filter(country => country.name.toLowerCase().includes(term) || country.code.toLowerCase() === term)
    .slice(0, props.maxMatches)
})

const invalid = computed(() => props.error ? 'true' as const : undefined)
const describedBy = computed(() => props.error ? errorId.value : undefined)
const pill = 'inline-flex h-9 items-center rounded-full border bg-card px-3.5 text-sm hover:border-muted-foreground disabled:cursor-not-allowed disabled:opacity-60'

function choose(country: T) {
  model.value = country.code
  search.value = ''
}
</script>

<template>
  <fieldset :disabled="disabled" class="m-0 flex min-w-0 flex-col gap-3 border-0 p-0">
    <legend class="mb-2 p-0 text-sm font-medium">
      {{ label }}
      <span v-if="optional" class="font-normal text-muted-foreground">(optional)</span>
    </legend>

    <div
      v-if="chosen"
      :class="['flex flex-wrap items-center gap-2.5 rounded-xl border px-3.5 py-2.5', error && 'border-2 border-danger']"
      :data-test="`${id}-chosen`"
    >
      <span class="flex min-w-0 flex-1 flex-col">
        <span class="text-sm font-medium">{{ chosen.name }}</span>
        <span v-if="detail?.(chosen)" class="text-xs text-muted-foreground">{{ detail(chosen) }}</span>
      </span>
      <button
        :id="id"
        type="button"
        class="inline-flex items-center gap-1 text-[13px] text-muted-foreground hover:text-foreground"
        :aria-invalid="invalid"
        :aria-describedby="describedBy"
        :aria-label="`Change ${label.toLowerCase()}, now ${chosen.name}`"
        :data-test="`${id}-clear`"
        @click="model = ''"
      >
        <X class="size-3.5" aria-hidden="true" />Change
      </button>
    </div>

    <template v-else>
      <div class="relative">
        <Search class="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
        <Input
          :id="id"
          v-model="search"
          class="pl-9"
          :placeholder="`Search ${label.toLowerCase()}`"
          :aria-label="`Search ${label.toLowerCase()}`"
          :aria-invalid="invalid"
          :aria-describedby="describedBy"
          autocomplete="off"
          :data-test="`${id}-search`"
        />
      </div>
      <div v-if="matches.length" class="flex flex-wrap gap-2" role="list" :aria-label="`Matching ${label.toLowerCase()}`">
        <button
          v-for="country in matches"
          :key="country.code"
          type="button"
          role="listitem"
          :class="pill"
          :data-test="`${id}-${country.code}`"
          @click="choose(country)"
        >
          {{ country.name }}
        </button>
      </div>
      <p v-else-if="search.trim()" class="m-0 text-[13px] text-muted-foreground">No country matches “{{ search.trim() }}”.</p>
      <div v-else-if="quick.length" class="flex flex-col gap-2">
        <span class="text-xs text-muted-foreground">{{ suggestedLabel }}</span>
        <div class="flex flex-wrap gap-2">
          <button
            v-for="country in quick"
            :key="country.code"
            type="button"
            :class="pill"
            :data-test="`${id}-${country.code}`"
            @click="choose(country)"
          >
            {{ country.name }}
          </button>
        </div>
      </div>
    </template>

    <FieldError v-if="error" :id="errorId">{{ error }}</FieldError>
    <FieldError v-else-if="loadError" :id="`${id}-load-error`">{{ loadError }}</FieldError>
  </fieldset>
</template>
