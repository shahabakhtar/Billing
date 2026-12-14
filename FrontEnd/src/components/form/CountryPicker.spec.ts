import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import CountryPicker from './CountryPicker.vue'

const countries = [
  { code: 'PK', name: 'Pakistan', regionName: 'Asia' },
  { code: 'PE', name: 'Peru', regionName: null },
  { code: 'PT', name: 'Portugal', regionName: 'Europe' },
]

function mountPicker(props: Record<string, unknown> = {}) {
  const view = mount(CountryPicker, {
    props: {
      'id': 'country',
      'label': 'Country',
      countries,
      'modelValue': '',
      'onUpdate:modelValue': (value: string) => view.setProps({ modelValue: value }),
      ...props,
    },
  })
  return view
}

describe('CountryPicker', () => {
  it('suggests countries, then searches by name or code and picks one', async () => {
    const view = mountPicker({ suggested: [countries[0]], detail: (country: { regionName: string | null }) => country.regionName ?? 'No region' })

    expect(view.find('[data-test="country-PK"]').exists()).toBe(true)
    expect(view.find('[data-test="country-PT"]').exists()).toBe(false)

    await view.find('[data-test="country-search"]').setValue('port')
    await view.find('[data-test="country-PT"]').trigger('click')

    expect(view.props('modelValue')).toBe('PT')
    expect(view.find('[data-test="country-chosen"]').text()).toContain('Europe')

    await view.find('[data-test="country-clear"]').trigger('click')
    expect(view.props('modelValue')).toBe('')
  })

  it('marks the search box invalid and links it to the error', async () => {
    const view = mountPicker({ error: 'Choose a country.' })

    const input = view.find('[data-test="country-search"]')
    expect(input.attributes('aria-invalid')).toBe('true')
    expect(input.attributes('aria-describedby')).toBe('country-error')
    expect(view.find('#country-error').text()).toBe('Choose a country.')
    expect(view.find('fieldset').attributes('aria-invalid')).toBeUndefined()
  })

  it('says when nothing matches', async () => {
    const view = mountPicker()

    await view.find('[data-test="country-search"]').setValue('zz')

    expect(view.text()).toContain('No country matches “zz”.')
  })
})
