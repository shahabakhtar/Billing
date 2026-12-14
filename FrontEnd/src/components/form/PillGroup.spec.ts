import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import PillGroup from './PillGroup.vue'

const options = [{ value: 'small', label: 'Small' }, { value: 'large', label: 'Large' }]

describe('PillGroup', () => {
  it('chooses a pill, and clears it on a second click when clearable', async () => {
    const view = mount(PillGroup, { props: { 'id': 'size', 'label': 'Size', options, 'clearable': true, 'modelValue': null, 'onUpdate:modelValue': (value: unknown) => view.setProps({ modelValue: value as string }) } })

    await view.find('[data-test="size-large"]').trigger('click')
    expect(view.find('[data-test="size-large"]').attributes('aria-checked')).toBe('true')

    await view.find('[data-test="size-large"]').trigger('click')
    expect(view.props('modelValue')).toBeNull()
  })

  it('moves the choice with the arrow keys and marks an error on the group', async () => {
    const view = mount(PillGroup, { props: { 'id': 'size', 'label': 'Size', options, 'error': 'Choose a size.', 'modelValue': 'small', 'onUpdate:modelValue': (value: unknown) => view.setProps({ modelValue: value as string }) } })

    await view.find('[data-test="size-small"]').trigger('keydown', { key: 'ArrowRight' })

    expect(view.props('modelValue')).toBe('large')
    expect(view.findAll('[role="radio"]').every(pill => pill.attributes('aria-invalid') === 'true')).toBe(true)
    expect(view.find('fieldset').attributes('aria-invalid')).toBeUndefined()
    expect(view.text()).toContain('Choose a size.')
  })
})
