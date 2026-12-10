<script setup lang="ts">
import type { DateInput } from '@/lib/format/date'
import { computed } from 'vue'
import { EMPTY, formatDate, formatDateTime, formatTime, toDate } from '@/lib/format/date'

/**
 * A date, a date and time, or a time, in the portal's formats ("10 Dec 2026", "10 Dec 2026, 18:00", "18:00").
 * Shown in the admin's time zone unless `timeZone` names another (such as 'UTC'), which is then written after it.
 * A missing date shows a dash. The full date and time is in a <time> element for screen readers and copying.
 *
 *   <DateText :value="invoice.issuedAt" type="dateTime" />
 */
const props = withDefaults(defineProps<{ value: DateInput, type?: 'date' | 'dateTime' | 'time', timeZone?: string }>(), { type: 'date' })

const date = computed(() => toDate(props.value))

const text = computed(() => {
  if (!date.value) return EMPTY
  if (!props.timeZone) {
    return props.type === 'dateTime' ? formatDateTime(date.value) : props.type === 'time' ? formatTime(date.value) : formatDate(date.value)
  }
  const day = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', year: 'numeric', timeZone: props.timeZone }).format(date.value)
  const time = new Intl.DateTimeFormat('en-GB', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23', timeZone: props.timeZone }).format(date.value)
  if (props.type === 'date') return day
  return props.type === 'time' ? `${time} ${props.timeZone}` : `${day}, ${time} ${props.timeZone}`
})
</script>

<template>
  <time v-if="date" :datetime="date.toISOString()">{{ text }}</time>
  <span v-else>{{ text }}</span>
</template>
