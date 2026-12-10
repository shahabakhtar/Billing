<script setup lang="ts">
import type { DateValue } from '@internationalized/date'
import { CalendarDays, X } from '@lucide/vue'
import { computed, ref, useId, watch } from 'vue'
import { Button } from '@/components/ui/button'
import { Calendar } from '@/components/ui/calendar'
import { Popover, PopoverAnchor, PopoverContent } from '@/components/ui/popover'
import { formatDate } from '@/lib/format/date'
import { formatTyped, fromCalendarDate, parseDateValue, parseTyped, startOfDay, toCalendarDate, toDateOnly } from '@/lib/dates'

/**
 * A date typed as DD/MM/YYYY or chosen from a calendar. Without `showTime` the value is '2026-12-10';
 * with it the value is an ISO time in UTC, entered in the admin's own time zone. Null when empty or unreadable.
 * Attributes from FormField (id, aria-invalid, aria-describedby) go to the text box.
 *
 *   <DatePicker v-model="startsOn" v-bind="field" :min-date="today" />
 *   <DatePicker v-model="until" v-bind="field" show-time />
 */
defineOptions({ inheritAttrs: false })
const props = withDefaults(defineProps<{
  showTime?: boolean
  minDate?: string | Date | null
  maxDate?: string | Date | null
  placeholder?: string
  disabled?: boolean
  /** Shows the clear button when there is a value. */
  clearable?: boolean
}>(), { clearable: true })
const model = defineModel<string | null>({ default: null })

const open = ref(false)
const text = ref('')
const typedError = ref<string | null>(null)
const hour = ref('00')
const minute = ref('00')
const errorId = `${useId()}-date-error`

const format = computed(() => props.showTime ? 'DD/MM/YYYY HH:mm' : 'DD/MM/YYYY')
const min = computed(() => parseDateValue(props.minDate ?? null))
const max = computed(() => parseDateValue(props.maxDate ?? null))
const current = computed(() => parseDateValue(model.value))
const calendarValue = computed(() => current.value ? toCalendarDate(current.value) : undefined)

watch(current, (date) => {
  // A typed date that could not be read empties the value but keeps the text, so it can be corrected.
  text.value = date ? formatTyped(date, props.showTime) : typedError.value ? text.value : ''
  hour.value = String(date?.getHours() ?? 0).padStart(2, '0')
  minute.value = String(date?.getMinutes() ?? 0).padStart(2, '0')
  if (date) typedError.value = null
}, { immediate: true })

function outOfRange(date: Date) {
  const day = startOfDay(date)
  if (min.value && day < startOfDay(min.value)) return `Choose a date from ${formatDate(min.value)}.`
  if (max.value && day > startOfDay(max.value)) return `Choose a date up to ${formatDate(max.value)}.`
  return null
}

function emitDate(date: Date | null) {
  model.value = !date ? null : props.showTime ? date.toISOString() : toDateOnly(date)
}

function commitTyped() {
  const trimmed = text.value.trim()
  if (!trimmed) {
    typedError.value = null
    emitDate(null)
    return
  }
  const date = parseTyped(trimmed, props.showTime)
  typedError.value = !date ? `Enter a real date as ${format.value}.` : outOfRange(date)
  emitDate(typedError.value ? null : date)
}

function pick(value: DateValue | undefined) {
  if (!value) return
  const day = fromCalendarDate(value)
  if (props.showTime) day.setHours(Number(hour.value) || 0, Number(minute.value) || 0)
  typedError.value = null
  emitDate(day)
  if (!props.showTime) open.value = false
}

function setTime() {
  const h = Math.min(23, Math.max(0, Number(hour.value) || 0))
  const m = Math.min(59, Math.max(0, Number(minute.value) || 0))
  hour.value = String(h).padStart(2, '0')
  minute.value = String(m).padStart(2, '0')
  if (!current.value) return
  const date = new Date(current.value)
  date.setHours(h, m, 0, 0)
  emitDate(date)
}

function clear() {
  typedError.value = null
  emitDate(null)
  text.value = ''
}

function today() {
  pick(toCalendarDate(new Date()))
}

const timeZone = (() => {
  const offset = -new Date().getTimezoneOffset()
  const abs = Math.abs(offset)
  return `UTC${offset < 0 ? '-' : '+'}${String(Math.floor(abs / 60)).padStart(2, '0')}:${String(abs % 60).padStart(2, '0')}`
})()

const isDateDisabled = (value: DateValue) => !!outOfRange(fromCalendarDate(value))
</script>

<template>
  <Popover v-model:open="open">
    <PopoverAnchor as-child>
      <div class="flex flex-col gap-1.5">
        <div
          :class="[
            'flex h-10 w-full items-center gap-1 rounded-lg border bg-card pr-1 transition-colors focus-within:border-ring focus-within:ring-3 focus-within:ring-ring/20',
            typedError || $attrs['aria-invalid'] ? 'border-2 border-danger ring-3 ring-danger/15 focus-within:border-danger' : 'border-input hover:border-c2',
            disabled ? 'pointer-events-none bg-muted opacity-50' : '',
          ]"
        >
          <input
            v-bind="$attrs"
            v-model="text"
            type="text"
            inputmode="numeric"
            autocomplete="off"
            :placeholder="placeholder ?? format"
            :disabled="disabled"
            :aria-invalid="typedError ? 'true' : ($attrs['aria-invalid'] as 'true' | undefined)"
            :aria-describedby="[typedError ? errorId : null, $attrs['aria-describedby']].filter(Boolean).join(' ') || undefined"
            class="h-full min-w-0 flex-1 bg-transparent pl-3 text-base tabular-nums outline-none placeholder:text-muted-foreground md:text-sm"
            data-test="date-input"
            @blur="commitTyped"
            @keydown.enter.prevent="commitTyped"
          >
          <button
            v-if="clearable && (model || text) && !disabled"
            type="button"
            class="inline-flex size-8 shrink-0 items-center justify-center rounded-md text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/20 focus-visible:outline-none"
            aria-label="Clear the date"
            data-test="date-clear"
            @click="clear"
          >
            <X class="size-3.5" aria-hidden="true" />
          </button>
          <button
            type="button"
            class="inline-flex size-8 shrink-0 items-center justify-center rounded-md text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/20 focus-visible:outline-none"
            :aria-label="showTime ? 'Choose a date and time' : 'Choose a date'"
            :aria-expanded="open"
            :disabled="disabled"
            data-test="date-open"
            @click="open = !open"
          >
            <CalendarDays class="size-4" aria-hidden="true" />
          </button>
        </div>
        <span v-if="typedError" :id="errorId" role="alert" class="text-[13px] font-medium text-danger" data-test="date-error">{{ typedError }}</span>
      </div>
    </PopoverAnchor>
    <PopoverContent align="start" class="w-auto gap-0 rounded-xl p-3" @open-auto-focus.prevent>
      <Calendar
        :model-value="calendarValue"
        :default-placeholder="calendarValue ?? toCalendarDate(min && min > new Date() ? min : new Date())"
        :is-date-disabled="isDateDisabled"
        @update:model-value="pick"
      />
      <div v-if="showTime" class="mt-2.5 flex items-center gap-2 border-t border-line-soft pt-3 text-sm">
        <span class="flex-1 text-muted-foreground">Time <span class="text-xs">({{ timeZone }})</span></span>
        <input
          v-model="hour"
          inputmode="numeric"
          maxlength="2"
          aria-label="Hour"
          class="h-9 w-[52px] rounded-lg border border-input bg-card text-center tabular-nums outline-none focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/20"
          data-test="date-hour"
          @change="setTime"
        >
        <span aria-hidden="true">:</span>
        <input
          v-model="minute"
          inputmode="numeric"
          maxlength="2"
          aria-label="Minute"
          class="h-9 w-[52px] rounded-lg border border-input bg-card text-center tabular-nums outline-none focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/20"
          data-test="date-minute"
          @change="setTime"
        >
      </div>
      <div class="mt-3 flex justify-between gap-2 border-t border-line-soft pt-3">
        <Button type="button" size="sm" variant="ghost" @click="clear(); open = false">Clear</Button>
        <Button v-if="showTime" type="button" size="sm" data-test="date-done" @click="setTime(); open = false">Done</Button>
        <Button v-else type="button" size="sm" variant="outline" :disabled="!!outOfRange(new Date())" @click="today">Today</Button>
      </div>
    </PopoverContent>
  </Popover>
</template>
