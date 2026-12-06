<script setup lang="ts">
import { ChevronDown, ChevronLeft, ChevronRight } from '@lucide/vue'
import { computed } from 'vue'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuRadioGroup,
  DropdownMenuRadioItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { pageItems } from '@/lib/pagination'

/** The footer of a paged list: "Showing 1–10 of 42 …", rows per page, and the page buttons. */
const props = defineProps<{
  page: number
  totalPages: number
  totalItems: number
  /** Rows on the current page. */
  pageCount: number
  size: number
  sizes: readonly number[]
  /** What the rows are, singular and plural: ['admin user', 'admin users']. */
  noun: [string, string]
}>()

const emit = defineEmits<{
  'update:page': [page: number]
  'update:size': [size: number]
}>()

const current = computed(() => Math.min(props.page, props.totalPages))
const first = computed(() => (current.value - 1) * props.size + 1)
const last = computed(() => Math.min(props.totalItems, first.value + props.pageCount - 1))
const items = computed(() => pageItems(current.value, props.totalPages))
const summary = computed(() => props.totalItems === 0
  ? `No ${props.noun[1]}`
  : `Showing ${first.value}–${last.value} of ${props.totalItems} ${props.totalItems === 1 ? props.noun[0] : props.noun[1]}`)

const sizeValue = computed({
  get: () => String(props.size),
  set: (value: string) => emit('update:size', Number(value)),
})
</script>

<template>
  <div class="flex flex-wrap items-center justify-between gap-3 border-t border-line-soft px-4 py-2.5 text-[13px] text-muted-foreground tabular">
    <span data-test="count">{{ summary }}</span>
    <div class="flex flex-wrap items-center gap-3">
      <div class="hidden items-center gap-2 md:flex">
        <span>Rows per page</span>
        <DropdownMenu>
          <DropdownMenuTrigger as-child>
            <Button variant="outline" size="sm">
              {{ size }}
              <ChevronDown class="size-3" aria-hidden="true" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" class="min-w-[110px]">
            <DropdownMenuRadioGroup v-model="sizeValue">
              <DropdownMenuRadioItem v-for="option in sizes" :key="option" :value="String(option)">
                {{ option }}
              </DropdownMenuRadioItem>
            </DropdownMenuRadioGroup>
          </DropdownMenuContent>
        </DropdownMenu>
      </div>
      <nav class="flex items-center gap-1" aria-label="Pages">
        <Button variant="outline" size="icon-sm" :disabled="current <= 1" aria-label="Previous page" @click="emit('update:page', current - 1)">
          <ChevronLeft aria-hidden="true" />
        </Button>
        <template v-for="(item, index) in items" :key="index">
          <span v-if="item === 'gap'" class="px-1" aria-hidden="true">…</span>
          <button
            v-else
            type="button"
            :class="[
              'h-8 min-w-8 rounded-lg border px-2 text-[13px]',
              item === current ? 'border-primary bg-primary text-primary-foreground' : 'bg-card text-foreground hover:bg-accent',
            ]"
            :aria-current="item === current ? 'page' : undefined"
            :aria-label="`Page ${item}`"
            @click="emit('update:page', item)"
          >
            {{ item }}
          </button>
        </template>
        <Button variant="outline" size="icon-sm" :disabled="current >= totalPages" aria-label="Next page" @click="emit('update:page', current + 1)">
          <ChevronRight aria-hidden="true" />
        </Button>
      </nav>
    </div>
  </div>
</template>
