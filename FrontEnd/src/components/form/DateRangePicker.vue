<script setup lang="ts">
import type { DateRange } from 'reka-ui'
import type { DateRangeValue, DateShortcut } from '@/lib/dates'
import { CalendarDays, X } from '@lucide/vue'
import { useMediaQuery } from '@vueuse/core'
import { computed, ref, shallowRef, watch } from 'vue'
import { Popover, PopoverAnchor, PopoverContent } from '@/components/ui/popover'
import { RangeCalendar } from '@/components/ui/range-calendar'
import { formatDate } from '@/lib/format/date'
import { addDays, clampRange, fromCalendarDate, inclusiveDays, parseDateValue, sameDay, shortcutRange, startOfDay, toCalendarDate, toDateOnly } from '@/lib/dates'

/**
 * A start and an end day, chosen on a calendar or with shortcuts. The value is { from, to } as '2026-12-10',
 * or with `dateOnly` off as ISO times for the start of `from` and the end of `to` in the admin's time zone.
 * Choosing one day and closing means that day.
 *
 *   <DateRangePicker v-model="period" :max-selected-days="92" :max-date="new Date()" default-span="currentMonth" />
 */
defineOptions({ inheritAttrs: false })
const props = withDefaults(defineProps<{
  placeholder?: string
  shortcuts?: DateShortcut[]
  /** Fills an empty value with this shortcut when the field appears. */
  defaultSpan?: DateShortcut | null
  maxSelectedDays?: number | null
  minDate?: string | Date | null
  maxDate?: string | Date | null
  showClear?: boolean
  dateOnly?: boolean
  disabled?: boolean
}>(), {
  placeholder: 'Select dates',
  shortcuts: () => ['today', 'currentWeek', 'lastWeek', 'currentMonth', 'lastMonth', 'currentYear', 'lastYear'],
  defaultSpan: null,
  maxSelectedDays: null,
  showClear: true,
  dateOnly: true,
})
const model = defineModel<DateRangeValue | null>({ default: null })
const emit = defineEmits<{ change: [value: DateRangeValue], clear: [] }>()

const open = ref(false)
const twoMonths = useMediaQuery('(min-width: 640px)')
const min = computed(() => parseDateValue(props.minDate ?? null))
const max = computed(() => parseDateValue(props.maxDate ?? null))
const limits = computed(() => ({ maxDate: max.value, maxDays: props.maxSelectedDays }))

const range = computed<[Date, Date] | null>(() => {
  const from = parseDateValue(model.value?.from)
  const to = parseDateValue(model.value?.to)
  return from && to ? [startOfDay(from), startOfDay(to)] : null
})

const draft = shallowRef<DateRange>({ start: undefined, end: undefined })
watch(range, (value) => {
  draft.value = value ? { start: toCalendarDate(value[0]), end: toCalendarDate(value[1]) } : { start: undefined, end: undefined }
}, { immediate: true })

const shown = computed(() => {
  if (!range.value) return ''
  const [from, to] = range.value
  return sameDay(from, to) ? formatDate(from) : `${formatDate(from)} – ${formatDate(to)}`
})

function emitRange(from: Date, to: Date) {
  const value = props.dateOnly
    ? { from: toDateOnly(from), to: toDateOnly(to) }
    : { from: startOfDay(from).toISOString(), to: new Date(to.getFullYear(), to.getMonth(), to.getDate(), 23, 59, 59, 999).toISOString() }
  model.value = value
  emit('change', value)
}

const labels: Record<DateShortcut, string> = {
  today: 'Today',
  currentWeek: 'Current week',
  lastWeek: 'Last week',
  currentMonth: 'Current month',
  lastMonth: 'Last month',
  currentYear: 'Current year',
  lastYear: 'Last year',
}
const groups: { label: string, items: DateShortcut[] }[] = [
  { label: 'Day', items: ['today'] },
  { label: 'Week', items: ['currentWeek', 'lastWeek'] },
  { label: 'Month', items: ['currentMonth', 'lastMonth'] },
  { label: 'Year', items: ['currentYear', 'lastYear'] },
]

/** A shortcut is offered only if it fits: it starts on or before the latest day, and is not longer than allowed once cut at it. */
function shortcutDays(shortcut: DateShortcut): [Date, Date] | null {
  const [from, to] = shortcutRange(shortcut)
  const clamped = clampRange(from, to, { maxDate: max.value })
  if (!clamped) return null
  if (min.value && clamped[0] < startOfDay(min.value)) return null
  if (props.maxSelectedDays && inclusiveDays(clamped[0], clamped[1]) > props.maxSelectedDays) return null
  return clamped
}

const shortcutRows = computed(() => groups
  .map(group => ({
    label: group.label,
    items: group.items
      .filter(item => props.shortcuts.includes(item) && shortcutDays(item))
      .map(item => {
        const days = shortcutDays(item)!
        return { key: item, label: labels[item], active: !!range.value && sameDay(range.value[0], days[0]) && sameDay(range.value[1], days[1]) }
      }),
  }))
  .filter(group => group.items.length > 0))

function applyShortcut(shortcut: DateShortcut) {
  const days = shortcutDays(shortcut)
  if (!days) return
  emitRange(days[0], days[1])
  open.value = false
}

function onCalendar(value: DateRange) {
  draft.value = value
  if (!value.start || !value.end) return
  const clamped = clampRange(fromCalendarDate(value.start), fromCalendarDate(value.end), limits.value)
  if (clamped) emitRange(clamped[0], clamped[1])
}

function onOpenChange(value: boolean) {
  open.value = value
  if (value || !draft.value.start || draft.value.end) return
  // Only a start was chosen: that one day is the range.
  const day = fromCalendarDate(draft.value.start)
  emitRange(day, day)
}

function clear() {
  model.value = null
  emit('clear')
}

const isDateDisabled = (value: { year: number, month: number, day: number }) => {
  const day = new Date(value.year, value.month - 1, value.day)
  return (!!min.value && day < startOfDay(min.value)) || (!!max.value && day > startOfDay(max.value))
}

if (!model.value && props.defaultSpan && props.shortcuts.includes(props.defaultSpan)) {
  const days = shortcutDays(props.defaultSpan)
  if (days) emitRange(days[0], days[1])
}

const placeholderMonth = computed(() => {
  const anchor = range.value?.[1] ?? (max.value && max.value < new Date() ? max.value : new Date())
  return toCalendarDate(twoMonths.value ? addDays(new Date(anchor.getFullYear(), anchor.getMonth(), 1), -1) : anchor)
})
</script>

<template>
  <Popover :open="open" @update:open="onOpenChange">
    <PopoverAnchor as-child>
      <div
        :class="[
          'flex h-10 w-full items-center gap-1 rounded-lg border bg-card pr-1 transition-colors focus-within:border-ring focus-within:ring-3 focus-within:ring-ring/20',
          $attrs['aria-invalid'] ? 'border-2 border-danger ring-3 ring-danger/15' : 'border-input hover:border-c2',
          disabled ? 'pointer-events-none bg-muted opacity-50' : '',
        ]"
      >
        <button
          v-bind="$attrs"
          type="button"
          :disabled="disabled"
          :aria-expanded="open"
          aria-haspopup="dialog"
          class="flex h-full min-w-0 flex-1 items-center pl-3 text-left text-base tabular-nums outline-none md:text-sm"
          data-test="range-trigger"
          @click="onOpenChange(!open)"
        >
          <span v-if="shown" class="truncate" data-test="range-value">{{ shown }}</span>
          <span v-else class="text-muted-foreground">{{ placeholder }}</span>
        </button>
        <button
          v-if="showClear && model && !disabled"
          type="button"
          class="inline-flex size-8 shrink-0 items-center justify-center rounded-md text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/20 focus-visible:outline-none"
          aria-label="Clear the dates"
          data-test="range-clear"
          @click="clear"
        >
          <X class="size-3.5" aria-hidden="true" />
        </button>
        <span class="inline-flex size-8 shrink-0 items-center justify-center text-muted-foreground" aria-hidden="true"><CalendarDays class="size-4" /></span>
      </div>
    </PopoverAnchor>
    <PopoverContent align="end" class="w-auto max-w-[calc(100vw-2rem)] gap-0 rounded-xl p-3" @open-auto-focus.prevent>
      <RangeCalendar
        :model-value="draft"
        :default-placeholder="placeholderMonth"
        :number-of-months="twoMonths ? 2 : 1"
        :maximum-days="maxSelectedDays ?? undefined"
        :is-date-disabled="isDateDisabled"
        @update:model-value="onCalendar"
      />
      <div v-if="shortcutRows.length" class="mt-3 flex flex-col gap-2 border-t border-line-soft pt-3" data-test="range-shortcuts">
        <div v-for="row in shortcutRows" :key="row.label" class="flex items-center gap-2">
          <span class="w-13 shrink-0 text-[13px] text-muted-foreground">{{ row.label }}</span>
          <div class="flex flex-wrap gap-1.5">
            <button
              v-for="item in row.items"
              :key="item.key"
              type="button"
              :aria-pressed="item.active"
              :class="[
                'h-7 rounded-full border px-3 text-xs font-medium outline-none focus-visible:ring-3 focus-visible:ring-ring/20',
                item.active ? 'border-primary bg-primary text-primary-foreground' : 'border-input bg-card hover:border-c2',
              ]"
              :data-test="`shortcut-${item.key}`"
              @click="applyShortcut(item.key)"
            >
              {{ item.label }}
            </button>
          </div>
        </div>
      </div>
    </PopoverContent>
  </Popover>
</template>
