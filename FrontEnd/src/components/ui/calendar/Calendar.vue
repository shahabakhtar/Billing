<script setup lang="ts">
import type { CalendarRootEmits, CalendarRootProps } from 'reka-ui'
import { ChevronLeft, ChevronRight } from '@lucide/vue'
import {
  CalendarCell,
  CalendarCellTrigger,
  CalendarGrid,
  CalendarGridBody,
  CalendarGridHead,
  CalendarGridRow,
  CalendarHeadCell,
  CalendarHeader,
  CalendarHeading,
  CalendarNext,
  CalendarPrev,
  CalendarRoot,
  useForwardPropsEmits,
} from 'reka-ui'
import { dayClass, navClass } from './styles'

/** One month, Monday first. A thin styled wrapper over reka-ui's CalendarRoot; DatePicker builds on it. */
const props = withDefaults(defineProps<CalendarRootProps>(), { weekStartsOn: 1, locale: 'en-GB', fixedWeeks: false })
const emits = defineEmits<CalendarRootEmits>()
const forwarded = useForwardPropsEmits(props, emits)
</script>

<template>
  <CalendarRoot v-slot="{ grid, weekDays }" v-bind="forwarded" class="w-full sm:w-[252px]">
    <CalendarHeader class="mb-1.5 flex h-8 items-center justify-between">
      <CalendarPrev :class="navClass" aria-label="Previous month"><ChevronLeft class="size-4" aria-hidden="true" /></CalendarPrev>
      <CalendarHeading class="text-sm font-semibold" />
      <CalendarNext :class="navClass" aria-label="Next month"><ChevronRight class="size-4" aria-hidden="true" /></CalendarNext>
    </CalendarHeader>
    <CalendarGrid v-for="month in grid" :key="month.value.toString()" class="w-full table-fixed border-collapse">
      <CalendarGridHead>
        <CalendarGridRow>
          <CalendarHeadCell v-for="day in weekDays" :key="day" class="h-7 text-xs font-medium text-muted-foreground">{{ day.slice(0, 2) }}</CalendarHeadCell>
        </CalendarGridRow>
      </CalendarGridHead>
      <CalendarGridBody>
        <CalendarGridRow v-for="(week, index) in month.rows" :key="`week-${index}`">
          <CalendarCell v-for="date in week" :key="date.toString()" :date="date" class="p-px text-center">
            <CalendarCellTrigger :day="date" :month="month.value" :class="dayClass" />
          </CalendarCell>
        </CalendarGridRow>
      </CalendarGridBody>
    </CalendarGrid>
  </CalendarRoot>
</template>
