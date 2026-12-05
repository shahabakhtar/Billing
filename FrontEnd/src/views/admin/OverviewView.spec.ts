import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { ApiError } from '@/lib/api'
import { useAuthStore } from '@/stores/auth'
import OverviewView from './OverviewView.vue'

const get = vi.fn()
vi.mock('@/services/http', () => ({ api: { get: (...args: unknown[]) => get(...args) } }))

async function mountAt(path = '/') {
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/', component: OverviewView }] })
  await router.push(path)
  await router.isReady()
  const view = mount(OverviewView, { global: { plugins: [router] } })
  await flushPromises()
  return view
}

describe('OverviewView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    get.mockReset()
    const auth = useAuthStore()
    auth.user = {
      id: 'u1',
      firstName: 'Ayesha',
      lastName: 'Raza',
      fullName: 'Ayesha Raza',
      email: 'ayesha.raza@example.com',
      roleName: 'Finance Manager',
      defaultLoginPage: '/admin',
      permissions: ['read_invoices', 'create_invoices', 'read_plans'],
    }
    auth.token = 'jwt'
  })

  it('shows the API as online when /health answers', async () => {
    get.mockResolvedValue('Healthy')
    const view = await mountAt()
    expect(get).toHaveBeenCalledWith('/health')
    expect(view.find('[data-test="api-state"]').text()).toBe('Online')
  })

  it('shows the API as offline when /health fails', async () => {
    get.mockRejectedValue(new ApiError(0, 'Network error', 'The server could not be reached.'))
    const view = await mountAt()
    expect(view.find('[data-test="api-state"]').text()).toBe('Offline')
  })

  it('groups the role\'s permissions by page', async () => {
    get.mockResolvedValue('Healthy')
    const view = await mountAt()
    expect(view.text()).toContain('Welcome, Ayesha')
    expect(view.text()).toContain('Read, Create')
    expect(view.text()).toContain('3 permissions')
  })

  it('explains a blocked page', async () => {
    get.mockResolvedValue('Healthy')
    const view = await mountAt('/?denied=Admin%20users')
    expect(view.find('[role="alert"]').text()).toContain('You don\'t have access to Admin users.')
  })
})
