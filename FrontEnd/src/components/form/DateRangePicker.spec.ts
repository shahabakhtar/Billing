import type { DateRangeValue } from '@/lib/dates'
import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import DateRangePicker from './DateRangePicker.vue'

function mountPicker(start: DateRangeValue | null = null, props: Record<string, unknown> = {}) {
  const value = ref<DateRangeValue | null>(start)
  const view = mount(defineComponent({
    render: () => h(DateRangePicker, { ...props, 'modelValue': value.value, 'onUpdate:modelValue': (next: DateRangeValue | null) => { value.value = next } }),
  }), { attachTo: document.body })
  return { view, value }
}

async function open(view: ReturnType<typeof mountPicker>['view']) {
  await view.find('[data-test="range-trigger"]').trigger('click')
  await flushPromises()
}

const shortcut = (key: string) => document.querySelector<HTMLButtonElement>(`[data-test="shortcut-${key}"]`)

describe('DateRangePicker', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 11, 10, 15, 0))
  })
  afterEach(() => {
    vi.useRealTimers()
    document.body.innerHTML = ''
  })

  it('shows a range, and a single day as one date', () => {
    expect(mountPicker({ from: '2026-12-01', to: '2026-12-31' }).view.find('[data-test="range-value"]').text()).toBe('1 Dec 2026 – 31 Dec 2026')
    expect(mountPicker({ from: '2026-12-10', to: '2026-12-10' }).view.find('[data-test="range-value"]').text()).toBe('10 Dec 2026')
  })

  it('applies a shortcut and marks it as the current one', async () => {
    const { view, value } = mountPicker()
    await open(view)
    shortcut('lastMonth')!.click()
    await flushPromises()
    expect(value.value).toEqual({ from: '2026-11-01', to: '2026-11-30' })

    await open(view)
    expect(shortcut('lastMonth')!.getAttribute('aria-pressed')).toBe('true')
  })

  it('hides shortcuts that start after the latest day or run past the day limit', async () => {
    const { view } = mountPicker(null, { maxDate: '2026-12-10', maxSelectedDays: 31 })
    await open(view)
    expect(shortcut('currentMonth')).not.toBeNull()
    expect(shortcut('currentYear')).toBeNull()
    expect(shortcut('lastYear')).toBeNull()
  })

  it('cuts the current month at the latest day', async () => {
    const { view, value } = mountPicker(null, { maxDate: '2026-12-10' })
    await open(view)
    shortcut('currentMonth')!.click()
    await flushPromises()
    expect(value.value).toEqual({ from: '2026-12-01', to: '2026-12-10' })
  })

  it('fills an empty value with the default span', () => {
    const { value } = mountPicker(null, { defaultSpan: 'currentWeek' })
    expect(value.value).toEqual({ from: '2026-12-07', to: '2026-12-13' })
  })

  it('sends times for the start and end of the days when dateOnly is off', async () => {
    const { view, value } = mountPicker(null, { dateOnly: false })
    await open(view)
    shortcut('today')!.click()
    await flushPromises()
    expect(value.value).toEqual({ from: new Date(2026, 11, 10).toISOString(), to: new Date(2026, 11, 10, 23, 59, 59, 999).toISOString() })
  })

  it('clears the value', async () => {
    const { view, value } = mountPicker({ from: '2026-12-01', to: '2026-12-31' })
    await view.find('[data-test="range-clear"]').trigger('click')
    expect(value.value).toBeNull()
  })
})
