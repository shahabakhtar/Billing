import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import DateText from './DateText.vue'

describe('DateText', () => {
  const value = new Date(2026, 11, 10, 18, 5)

  it('shows a date, a date and time, or a time', () => {
    expect(mount(DateText, { props: { value } }).text()).toBe('10 Dec 2026')
    expect(mount(DateText, { props: { value, type: 'dateTime' } }).text()).toBe('10 Dec 2026, 18:05')
    expect(mount(DateText, { props: { value, type: 'time' } }).text()).toBe('18:05')
  })

  it('writes the time zone after a time shown in another one', () => {
    const utc = mount(DateText, { props: { value: '2026-12-10T13:00:00Z', type: 'dateTime', timeZone: 'UTC' } })
    expect(utc.text()).toBe('10 Dec 2026, 13:00 UTC')
    expect(utc.find('time').attributes('datetime')).toBe('2026-12-10T13:00:00.000Z')
  })

  it('shows a dash for a missing date', () => {
    expect(mount(DateText, { props: { value: null } }).text()).toBe('—')
  })
})
