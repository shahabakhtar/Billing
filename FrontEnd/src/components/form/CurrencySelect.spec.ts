import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import CurrencySelect from './CurrencySelect.vue'

function mountPicker(start = 'PKR') {
  const value = ref(start)
  const view = mount(defineComponent({
    render: () => h(CurrencySelect, { 'modelValue': value.value as never, 'onUpdate:modelValue': (code: string) => { value.value = code } }),
  }), { attachTo: document.body })
  return { view, value }
}

async function open(view: ReturnType<typeof mountPicker>['view']) {
  await view.find('[role="combobox"]').trigger('click')
  await flushPromises()
  return document.querySelector<HTMLInputElement>('[data-test="currency-search"]')!
}

describe('CurrencySelect', () => {
  it('shows the chosen currency with its flag', () => {
    const { view } = mountPicker('PKR')

    const button = view.find('[role="combobox"]')
    expect(button.text()).toContain('PKR')
    expect(button.text()).toContain('Pakistani rupee')
    expect(button.find('img').attributes('src')).toBe('https://flagcdn.com/w40/pk.png')
    view.unmount()
  })

  it('finds a currency by code first, then by name, and lists only currencies that can be billed in', async () => {
    const { view } = mountPicker()
    const search = await open(view)

    search.value = 'dirham'
    search.dispatchEvent(new Event('input'))
    await flushPromises()
    const names = [...document.querySelectorAll('[role="option"]')].map(option => option.textContent)
    expect(names.some(name => name!.includes('AED'))).toBe(true)
    expect(names.some(name => name!.includes('MAD'))).toBe(true)

    search.value = 'xau'
    search.dispatchEvent(new Event('input'))
    await flushPromises()
    expect(document.querySelector('[data-test="currency-XAU"]')).toBeNull()
    view.unmount()
  })

  it('picks the highlighted currency with the keyboard', async () => {
    const { view, value } = mountPicker()
    const search = await open(view)

    search.value = 'eur'
    search.dispatchEvent(new Event('input'))
    await flushPromises()
    search.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }))
    await flushPromises()

    expect(value.value).toBe('EUR')
    view.unmount()
  })
})
