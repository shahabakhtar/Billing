import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { h } from 'vue'
import type { StatusTone } from '@/components/display/status'
import DataPagination from '@/components/data/DataPagination.vue'
import FilterSelect from '@/components/data/FilterSelect.vue'
import MultiFilterSelect from '@/components/data/MultiFilterSelect.vue'
import SelectionBar from '@/components/data/SelectionBar.vue'
import StatusBadge from '@/components/display/StatusBadge.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import UserAvatar from '@/components/display/UserAvatar.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import FormField from '@/components/form/FormField.vue'
import PasswordInput from '@/components/form/PasswordInput.vue'

describe('FormField', () => {
  function field(props: { error?: string, hint?: string }) {
    return mount(FormField, {
      props: { id: 'email', label: 'Email', ...props },
      slots: { default: (control: Record<string, unknown>) => h('input', control) },
    })
  }

  it('links the label to the control', () => {
    const view = field({})
    expect(view.find('label').attributes('for')).toBe('email')
    expect(view.find('input').attributes('id')).toBe('email')
    expect(view.find('input').attributes('aria-invalid')).toBeUndefined()
  })

  it('marks the control invalid and points it at the error', () => {
    const view = field({ error: 'Enter your email.', hint: 'Work address' })
    const input = view.find('input')
    expect(input.attributes('aria-invalid')).toBe('true')
    expect(view.find(`#${input.attributes('aria-describedby')}`).text()).toBe('Enter your email.')
    expect(view.text()).not.toContain('Work address')
  })

  it('shows the hint when there is no error', () => {
    const view = field({ hint: 'Work address' })
    expect(view.find(`#${view.find('input').attributes('aria-describedby')}`).text()).toBe('Work address')
  })
})

describe('PasswordInput', () => {
  it('passes attributes to the input and toggles visibility', async () => {
    const view = mount(PasswordInput, { attrs: { id: 'password' } })
    expect(view.find('input').attributes('id')).toBe('password')
    expect(view.find('input').attributes('type')).toBe('password')
    await view.find('button[aria-label="Show password"]').trigger('click')
    expect(view.find('input').attributes('type')).toBe('text')
  })
})

describe('AppAlert', () => {
  it('is an alert for danger and a status for info', () => {
    expect(mount(AppAlert, { props: { variant: 'danger', title: 'Failed' } }).attributes('role')).toBe('alert')
    expect(mount(AppAlert, { slots: { default: 'Note' } }).attributes('role')).toBe('status')
  })
})

describe('StatusDot and StatusBadge', () => {
  it('draws each tone in its own colour and shape', () => {
    const classes = (tone: StatusTone) => mount(StatusDot, { props: { tone } }).classes()
    expect(classes('success')).toEqual(expect.arrayContaining(['bg-success', 'rounded-full']))
    expect(classes('info')).toEqual(expect.arrayContaining(['ring-info', 'rounded-full']))
    expect(classes('warning')).toEqual(expect.arrayContaining(['bg-warning', 'rotate-45']))
    expect(classes('danger')).toEqual(expect.arrayContaining(['bg-danger', 'rounded-[2px]']))
    expect(classes('neutral')).toEqual(expect.arrayContaining(['bg-neutral', 'rounded-full']))
  })

  it('shows the label with a matching dot in a badge', () => {
    const view = mount(StatusBadge, { props: { tone: 'danger' }, slots: { default: 'Overdue' } })
    expect(view.text()).toBe('Overdue')
    expect(view.classes()).toContain('text-danger')
    expect(view.find('span[aria-hidden="true"]').attributes('data-tone')).toBe('danger')
  })
})

describe('UserAvatar', () => {
  const person = { firstName: 'Ayesha', lastName: 'Raza', email: 'ayesha.raza@example.com' }

  it('shows initials when there is no photo', () => {
    const view = mount(UserAvatar, { props: { ...person, src: '' } })
    expect(view.find('img').exists()).toBe(false)
    expect(view.text()).toBe('AR')
  })

  it('shows the photo, including a base64 data URL', () => {
    const src = 'data:image/webp;base64,UklGRhIAAABXRUJQ'
    const view = mount(UserAvatar, { props: { ...person, src } })
    expect(view.find('img').attributes('src')).toBe(src)
    expect(view.text()).toBe('')
  })

  it('falls back to initials when the photo fails, and retries a new one', async () => {
    const view = mount(UserAvatar, { props: { ...person, src: '/missing.png' } })
    await view.find('img').trigger('error')
    expect(view.find('img').exists()).toBe(false)
    expect(view.text()).toBe('AR')
    await view.setProps({ src: '/new.png' })
    expect(view.find('img').attributes('src')).toBe('/new.png')
  })
})

describe('FilterSelect and MultiFilterSelect', () => {
  const options = [
    { value: 'Active', label: 'Active' },
    { value: 'Invited', label: 'Invited' },
    { value: 'Locked', label: 'Locked' },
  ]
  const single = (modelValue?: string) =>
    mount(FilterSelect, { props: { label: 'Status', options, modelValue }, attrs: { 'data-test': 'status-filter' } })
  const multi = (modelValue?: string[]) =>
    mount(MultiFilterSelect, { props: { label: 'Status', options, modelValue } }).find('[data-test="filter-value"]')

  it('show only the label while unset', () => {
    expect(single().find('[data-test="filter-value"]').exists()).toBe(false)
    expect(multi(undefined).exists()).toBe(false)
  })

  it('show the one chosen value, and pass attributes to the button', () => {
    const view = single('Locked')
    expect(view.find('[data-test="filter-value"]').text()).toBe('Locked')
    expect(view.find('button').attributes('data-test')).toBe('status-filter')
  })

  it('list up to two of several values in the menu\'s order, then shorten', () => {
    expect(multi(['Locked', 'Invited']).text()).toBe('Invited, Locked')
    expect(multi(['Locked', 'Active', 'Invited']).text()).toBe('Active +2')
  })
})

describe('SelectionBar', () => {
  it('counts the selection and clears it', async () => {
    const view = mount(SelectionBar, { props: { count: 1, noun: ['admin user', 'admin users'] }, slots: { default: '<button>Lock</button>' } })
    expect(view.find('[data-test="selected-count"]').text()).toBe('1 admin user selected')
    await view.setProps({ count: 3 })
    expect(view.find('[data-test="selected-count"]').text()).toBe('3 admin users selected')
    await view.find('button').trigger('click')
    expect(view.emitted('clear')).toHaveLength(1)
  })
})

describe('DataPagination', () => {
  const base = { page: 2, totalPages: 3, totalItems: 25, pageCount: 10, size: 10, sizes: [10, 25], noun: ['admin user', 'admin users'] as [string, string] }

  it('says which rows are showing', () => {
    expect(mount(DataPagination, { props: base }).find('[data-test="count"]').text()).toBe('Showing 11–20 of 25 admin users')
    expect(mount(DataPagination, { props: { ...base, page: 1, totalPages: 1, totalItems: 1, pageCount: 1 } }).find('[data-test="count"]').text())
      .toBe('Showing 1–1 of 1 admin user')
  })

  it('asks for the next and a chosen page', async () => {
    const view = mount(DataPagination, { props: base })
    expect(view.find('[aria-current="page"]').text()).toBe('2')
    await view.find('button[aria-label="Next page"]').trigger('click')
    await view.find('button[aria-label="Page 1"]').trigger('click')
    expect(view.emitted('update:page')).toEqual([[3], [1]])
  })
})
