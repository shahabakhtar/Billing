import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import DatePicker from './DatePicker.vue'

function mountPicker(start: string | null = null, props: Record<string, unknown> = {}) {
  const value = ref<string | null>(start)
  const view = mount(defineComponent({
    render: () => h(DatePicker, { ...props, 'modelValue': value.value, 'onUpdate:modelValue': (next: string | null) => { value.value = next } }),
  }), { attachTo: document.body })
  return { view, value }
}

async function type(view: ReturnType<typeof mountPicker>['view'], text: string) {
  const input = view.find('[data-test="date-input"]')
  await input.setValue(text)
  await input.trigger('blur')
  await flushPromises()
}

const dayButton = (label: string) => [...document.querySelectorAll<HTMLElement>('[data-reka-calendar-cell-trigger]')].find(cell => cell.textContent?.trim() === label && !cell.hasAttribute('data-outside-view'))!

describe('DatePicker', () => {
  afterEach(() => { document.body.innerHTML = '' })

  it('shows the value as DD/MM/YYYY', () => {
    const { view } = mountPicker('2026-12-10')
    expect((view.find('[data-test="date-input"]').element as HTMLInputElement).value).toBe('10/12/2026')
  })

  it('reads a typed date into YYYY-MM-DD', async () => {
    const { view, value } = mountPicker()
    await type(view, '5/1/2027')
    expect(value.value).toBe('2027-01-05')
    expect((view.find('[data-test="date-input"]').element as HTMLInputElement).value).toBe('05/01/2027')
  })

  it('keeps an unreadable date on screen, says why, and empties the value', async () => {
    const { view, value } = mountPicker('2026-12-10')
    await type(view, '31/02/2026')
    expect(value.value).toBeNull()
    expect(view.find('[data-test="date-error"]').text()).toBe('Enter a real date as DD/MM/YYYY.')
    expect((view.find('[data-test="date-input"]').element as HTMLInputElement).value).toBe('31/02/2026')
    expect(view.find('[data-test="date-input"]').attributes('aria-invalid')).toBe('true')
  })

  it('refuses a typed date before the earliest allowed', async () => {
    const { view, value } = mountPicker(null, { minDate: '2026-12-10' })
    await type(view, '09/12/2026')
    expect(value.value).toBeNull()
    expect(view.find('[data-test="date-error"]').text()).toBe('Choose a date from 10 Dec 2026.')
  })

  it('picks a day from the calendar and closes', async () => {
    const { view, value } = mountPicker('2026-12-10')
    await view.find('[data-test="date-open"]').trigger('click')
    await flushPromises()
    dayButton('15').click()
    await flushPromises()
    expect(value.value).toBe('2026-12-15')
    expect(document.querySelector('[data-reka-calendar-cell-trigger]')).toBeNull()
  })

  it('with time, keeps the chosen time and sends an ISO time', async () => {
    const { view, value } = mountPicker(new Date(2026, 11, 10, 18, 30).toISOString(), { showTime: true })
    expect((view.find('[data-test="date-input"]').element as HTMLInputElement).value).toBe('10/12/2026 18:30')
    await view.find('[data-test="date-open"]').trigger('click')
    await flushPromises()
    dayButton('12').click()
    await flushPromises()
    expect(value.value).toBe(new Date(2026, 11, 12, 18, 30).toISOString())

    const hour = document.querySelector<HTMLInputElement>('[data-test="date-hour"]')!
    hour.value = '9'
    hour.dispatchEvent(new Event('input'))
    hour.dispatchEvent(new Event('change'))
    await flushPromises()
    expect(value.value).toBe(new Date(2026, 11, 12, 9, 30).toISOString())
  })

  it('clears the value', async () => {
    const { view, value } = mountPicker('2026-12-10')
    await view.find('[data-test="date-clear"]').trigger('click')
    expect(value.value).toBeNull()
  })
})
