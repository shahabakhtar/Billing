import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/lib/api'
import HomeView from './HomeView.vue'

const get = vi.fn()
vi.mock('@/services/http', () => ({ api: { get: (...args: unknown[]) => get(...args) } }))
vi.mock('vue-sonner', () => ({ toast: { error: vi.fn() } }))

describe('HomeView', () => {
  // Block body on purpose: a function returned from beforeEach runs as a cleanup step.
  beforeEach(() => {
    get.mockReset()
  })

  it('shows the API as online when /health answers', async () => {
    get.mockResolvedValue('Healthy')

    const view = mount(HomeView)
    await flushPromises()

    expect(get).toHaveBeenCalledWith('/health')
    expect(view.text()).toContain('Online')
  })

  it('shows the API as offline when /health fails', async () => {
    get.mockRejectedValue(new ApiError(0, 'Network error', 'The server could not be reached.'))

    const view = mount(HomeView)
    await flushPromises()

    expect(view.text()).toContain('Offline')
  })
})
