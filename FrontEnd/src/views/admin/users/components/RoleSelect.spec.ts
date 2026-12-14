import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import RoleSelect from './RoleSelect.vue'

const roles = [
  { id: 'owner', name: 'Owner', description: 'Everything', isSuper: true },
  { id: 'support', name: 'Support', description: 'Reads customers', isSuper: false },
]

describe('RoleSelect', () => {
  it('puts FormField\'s invalid state on every radio and draws the list red', () => {
    const view = mount(RoleSelect, {
      props: { 'roles': roles, 'modelValue': '' },
      attrs: { 'id': 'create-role', 'aria-invalid': 'true', 'aria-describedby': 'create-role-message', 'data-test': 'role' },
    })

    const radios = view.findAll('input[type="radio"]')
    expect(radios.every(radio => radio.attributes('aria-invalid') === 'true')).toBe(true)
    expect(radios.every(radio => radio.attributes('aria-describedby') === 'create-role-message')).toBe(true)
    expect(radios[0]!.attributes('id')).toBe('create-role')
    const list = view.find('[role="radiogroup"]')
    expect(list.attributes('aria-invalid')).toBeUndefined()
    expect(list.attributes('id')).toBeUndefined()
    expect(list.attributes('data-test')).toBe('role')
    expect(list.classes()).toContain('border-danger')
  })

  it('is not red when valid', () => {
    const view = mount(RoleSelect, { props: { roles, modelValue: 'owner' } })

    expect(view.find('input').attributes('aria-invalid')).toBeUndefined()
    expect(view.find('[role="radiogroup"]').classes()).not.toContain('border-danger')
  })
})
