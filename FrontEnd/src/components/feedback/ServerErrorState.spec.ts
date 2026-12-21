import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import ServerErrorState from './ServerErrorState.vue'

describe('ServerErrorState', () => {
  it('shows the title and asks to try again', async () => {
    const view = mount(ServerErrorState, { props: { title: 'Couldn\'t load the organization. Please try again.' } })
    expect(view.get('[data-test="server-error-title"]').text()).toBe('Couldn\'t load the organization. Please try again.')
    expect(view.get('img').attributes('src')).toBe('/ServerError.svg')
    await view.get('[data-test="retry"]').trigger('click')
    expect(view.emitted('retry')).toHaveLength(1)
  })
})
