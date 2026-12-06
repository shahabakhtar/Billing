<script setup lang="ts" generic="T extends string">
import type { FilterOption } from './types'
import { computed, ref } from 'vue'
import StatusDot from '@/components/display/StatusDot.vue'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuCheckboxItem,
  DropdownMenuContent,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import FilterTrigger from './FilterTrigger.vue'

defineOptions({ inheritAttrs: false })

/**
 * A toolbar filter that picks several values ("Status | Invited, Locked", or "Invited +2" for three or more).
 * The menu stays open while ticking; Done closes it, Clear empties the filter. For one value use FilterSelect.
 * Pair it with `manyOf(...)` in the page's ListQueryConfig so the choice lives in the URL as `?status=a,b`.
 * Attributes (data-test, …) go to the button.
 */
const props = defineProps<{
  label: string
  options: FilterOption<T>[]
}>()

/** The chosen values in the order of `options`; undefined when nothing is chosen. */
const model = defineModel<T[] | undefined>()

const open = ref(false)
const chosen = computed(() => props.options.filter(option => model.value?.includes(option.value)))
const summary = computed(() => {
  const labels = chosen.value.map(option => option.label)
  return labels.length > 2 ? `${labels[0]} +${labels.length - 1}` : labels.join(', ')
})

function toggle(value: T, on: boolean) {
  const next = props.options
    .map(option => option.value)
    .filter(option => (option === value ? on : model.value?.includes(option)))
  model.value = next.length ? next : undefined
}
</script>

<template>
  <DropdownMenu v-model:open="open">
    <DropdownMenuTrigger as-child>
      <FilterTrigger :label="label" :summary="summary" v-bind="$attrs" />
    </DropdownMenuTrigger>
    <DropdownMenuContent align="start" class="w-[250px]">
      <DropdownMenuLabel>Filter by {{ label.toLowerCase() }}</DropdownMenuLabel>
      <DropdownMenuCheckboxItem
        v-for="option in options"
        :key="option.value"
        :model-value="model?.includes(option.value) ?? false"
        @select.prevent
        @update:model-value="(on: boolean) => toggle(option.value, on)"
      >
        <StatusDot v-if="option.tone" :tone="option.tone" />
        <span class="flex-1">{{ option.label }}</span>
        <span v-if="option.count !== undefined" class="text-[13px] text-muted-foreground tabular">{{ option.count }}</span>
      </DropdownMenuCheckboxItem>
      <DropdownMenuSeparator />
      <div class="flex items-center justify-between gap-2 px-1.5 py-1">
        <button
          type="button"
          class="h-8 text-[13px] font-medium text-muted-foreground underline underline-offset-3 hover:text-foreground disabled:no-underline disabled:opacity-50"
          :disabled="!chosen.length"
          @click="model = undefined"
        >
          Clear
        </button>
        <Button size="sm" @click="open = false">
          Done
        </Button>
      </div>
    </DropdownMenuContent>
  </DropdownMenu>
</template>
