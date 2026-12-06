<script setup lang="ts" generic="K extends string">
import { Columns3 } from '@lucide/vue'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuCheckboxItem,
  DropdownMenuContent,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'

/**
 * "Columns" menu of a table: turn optional columns on and off. `fixed` lists the columns that are always shown.
 * Pair with `useLocalStorage` so the choice is remembered.
 */
const props = defineProps<{
  options: { key: K, label: string }[]
  defaults: Record<K, boolean>
  fixed?: string[]
}>()

const model = defineModel<Record<K, boolean>>({ required: true })

function set(key: K, on: boolean) {
  model.value = { ...model.value, [key]: on }
}
</script>

<template>
  <DropdownMenu>
    <DropdownMenuTrigger as-child>
      <Button variant="outline" size="sm" class="hidden md:inline-flex">
        <Columns3 aria-hidden="true" />
        Columns
      </Button>
    </DropdownMenuTrigger>
    <DropdownMenuContent align="end" class="w-[200px]">
      <DropdownMenuLabel>Show columns</DropdownMenuLabel>
      <DropdownMenuCheckboxItem v-for="label in fixed ?? []" :key="label" :model-value="true" disabled>
        {{ label }}
      </DropdownMenuCheckboxItem>
      <DropdownMenuCheckboxItem
        v-for="option in props.options"
        :key="option.key"
        :model-value="model[option.key]"
        @select.prevent
        @update:model-value="(on: boolean) => set(option.key, on)"
      >
        {{ option.label }}
      </DropdownMenuCheckboxItem>
      <DropdownMenuSeparator />
      <button
        type="button"
        class="w-full rounded-md px-1.5 py-1 text-left text-[13px] text-muted-foreground hover:bg-accent hover:text-foreground"
        @click="model = { ...defaults }"
      >
        Reset to default
      </button>
    </DropdownMenuContent>
  </DropdownMenu>
</template>
