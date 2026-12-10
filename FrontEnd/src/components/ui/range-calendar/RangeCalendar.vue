<script setup lang="ts">
import type { RangeCalendarRootEmits, RangeCalendarRootProps } from 'reka-ui'
import { ChevronLeft, ChevronRight } from '@lucide/vue'
import {
  RangeCalendarCell,
  RangeCalendarCellTrigger,
  RangeCalendarGrid,
  RangeCalendarGridBody,
  RangeCalendarGridHead,
  RangeCalendarGridRow,
  RangeCalendarHeadCell,
  RangeCalendarHeading,
  RangeCalendarNext,
  RangeCalendarPrev,
  RangeCalendarRoot,
  useForwardPropsEmits,
} from 'reka-ui'
import { navClass, rangeDayClass } from '../calendar/styles'

/** One or more months side by side for choosing a start and an end, Monday first. DateRangePicker builds on it. */
const props = withDefaults(defineProps<RangeCalendarRootProps>(), { weekStartsOn: 1, locale: 'en-GB' })
const emits = defineEmits<RangeCalendarRootEmits>()
const forwarded = useForwardPropsEmits(props, emits)

const monthName = (month: { value: { year: number, month: number } }) =>
  new Intl.DateTimeFormat('en-GB', { month: 'long', year: 'numeric' }).format(new Date(month.value.year, month.value.month - 1, 1))
</script>

<template>
  <RangeCalendarRoot v-slot="{ grid, weekDays }" v-bind="forwarded" class="flex flex-col gap-5 sm:flex-row">
    <div v-for="(month, monthIndex) in grid" :key="month.value.toString()" class="w-full sm:w-[252px]">
      <div class="mb-1.5 flex h-8 items-center justify-between">
        <RangeCalendarPrev v-if="monthIndex === 0" :class="navClass" aria-label="Previous month"><ChevronLeft class="size-4" aria-hidden="true" /></RangeCalendarPrev>
        <span v-else class="size-8" />
        <span class="text-sm font-semibold">{{ monthName(month) }}</span>
        <RangeCalendarNext v-if="monthIndex === grid.length - 1" :class="navClass" aria-label="Next month"><ChevronRight class="size-4" aria-hidden="true" /></RangeCalendarNext>
        <span v-else class="size-8" />
      </div>
      <RangeCalendarHeading class="sr-only" />
      <RangeCalendarGrid class="w-full table-fixed border-collapse">
        <RangeCalendarGridHead>
          <RangeCalendarGridRow>
            <RangeCalendarHeadCell v-for="day in weekDays" :key="day" class="h-7 text-xs font-medium text-muted-foreground">{{ day.slice(0, 2) }}</RangeCalendarHeadCell>
          </RangeCalendarGridRow>
        </RangeCalendarGridHead>
        <RangeCalendarGridBody>
          <RangeCalendarGridRow v-for="(week, index) in month.rows" :key="`week-${index}`">
            <RangeCalendarCell v-for="date in week" :key="date.toString()" :date="date" class="py-px text-center">
              <RangeCalendarCellTrigger :day="date" :month="month.value" :class="rangeDayClass" />
            </RangeCalendarCell>
          </RangeCalendarGridRow>
        </RangeCalendarGridBody>
      </RangeCalendarGrid>
    </div>
  </RangeCalendarRoot>
</template>
