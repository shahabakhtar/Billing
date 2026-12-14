import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import CountrySelect from './CountrySelect.vue'

const countries = [
  { code: 'AE', name: 'United Arab Emirates' },
  { code: 'GB', name: 'United Kingdom' },
  { code: 'PK', name: 'Pakistan' },
  { code: 'US', name: 'United States' },
]

function mountPicker(start = '', attrs: Record<string, unknown> = {}) {
  const value = ref(start)
  const view = mount(defineComponent({
    render: () => h(CountrySelect, {
      countries,
      'clearable': true,
      'modelValue': value.value,
      'onUpdate:modelValue': (code: string) => { value.value = code },
      ...attrs,
    }),
  }), { attachTo: document.body })
  return { view, value }
}

async function open(view: ReturnType<typeof mountPicker>['view']) {
  await view.find('[role="combobox"]').trigger('click')
  await flushPromises()
  return document.querySelector<HTMLInputElement>('[data-test="country-search"]')!
}

async function type(search: HTMLInputElement, text: string) {
  search.value = text
  search.dispatchEvent(new Event('input'))
  await flushPromises()
}

describe('CountrySelect', () => {
  it('shows the placeholder, then the chosen country with its flag and code', async () => {
    const { view } = mountPicker()
    expect(view.find('[role="combobox"]').text()).toContain('Choose a country')

    await open(view)
    document.querySelector<HTMLElement>('[data-test="country-option-PK"]')!.click()
    await flushPromises()

    const button = view.find('[role="combobox"]')
    expect(button.text()).toContain('PK')
    expect(button.text()).toContain('Pakistan')
    expect(button.find('img').attributes('src')).toBe('https://flagcdn.com/w40/pk.png')
    view.unmount()
  })

  it('finds a country by its exact code first, then by name', async () => {
    const { view } = mountPicker()
    const search = await open(view)

    await type(search, 'united')
    expect(document.querySelectorAll('[role="option"]')).toHaveLength(3)

    await type(search, 'us')
    const first = document.querySelector('[role="option"]')!
    expect(first.getAttribute('data-test')).toBe('country-option-US')

    await type(search, 'zz')
    expect(document.body.textContent).toContain('No country matches "zz"')
    view.unmount()
  })

  it('picks the highlighted country with the keyboard', async () => {
    const { view, value } = mountPicker()
    const search = await open(view)

    await type(search, 'kingdom')
    search.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }))
    await flushPromises()

    expect(value.value).toBe('GB')
    view.unmount()
  })

  it('clears the choice', async () => {
    const { view, value } = mountPicker('PK')

    await view.find('[data-test="country-clear"]').trigger('click')

    expect(value.value).toBe('')
    view.unmount()
  })

  it('puts aria-invalid and the id on the button itself', () => {
    const { view } = mountPicker('', { 'id': 'countryCode', 'aria-invalid': 'true' })

    const button = view.find('[role="combobox"]')
    expect(button.attributes('id')).toBe('countryCode')
    expect(button.attributes('aria-invalid')).toBe('true')
    expect(view.find('div').attributes('aria-invalid')).toBeUndefined()
    view.unmount()
  })
})
