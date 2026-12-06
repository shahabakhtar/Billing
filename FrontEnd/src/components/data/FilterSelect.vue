<script setup lang="ts" generic="T extends string">
import type { FilterOption } from './types'
import { computed } from 'vue'
import StatusDot from '@/components/display/StatusDot.vue'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuLabel,
  DropdownMenuRadioGroup,
  DropdownMenuRadioItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import FilterTrigger from './FilterTrigger.vue'

defineOptions({ inheritAttrs: false })

/**
 * A toolbar filter that picks one value ("Status | Locked"); choosing "Any …" clears it. For several values use
 * MultiFilterSelect. Pair it with `oneOf(...)` in the page's ListQueryConfig. Attributes (data-test, …) go to
 * the button.
 */
const props = defineProps<{
  label: string
  options: FilterOption<T>[]
}>()

const model = defineModel<T | undefined>()

const ANY = '__any__'
const radioValue = computed({
  get: () => model.value ?? ANY,
  set: (value: string) => {
    model.value = value === ANY ? undefined : value as T
  },
})
const summary = computed(() => props.options.find(option => option.value === model.value)?.label ?? '')
</script>

<template>
  <DropdownMenu>
    <DropdownMenuTrigger as-child>
      <FilterTrigger :label="label" :summary="summary" v-bind="$attrs" />
    </DropdownMenuTrigger>
    <DropdownMenuContent align="start" class="w-[220px]">
      <DropdownMenuLabel>Filter by {{ label.toLowerCase() }}</DropdownMenuLabel>
      <DropdownMenuRadioGroup v-model="radioValue">
        <DropdownMenuRadioItem :value="ANY">
          Any {{ label.toLowerCase() }}
        </DropdownMenuRadioItem>
        <DropdownMenuRadioItem v-for="option in options" :key="option.value" :value="option.value">
          <StatusDot v-if="option.tone" :tone="option.tone" />
          <span class="flex-1">{{ option.label }}</span>
          <span v-if="option.count !== undefined" class="text-[13px] text-muted-foreground tabular">{{ option.count }}</span>
        </DropdownMenuRadioItem>
      </DropdownMenuRadioGroup>
    </DropdownMenuContent>
  </DropdownMenu>
</template>
