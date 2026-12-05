import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { ApiError } from '@/lib/api'
import { useAuthStore } from '@/stores/auth'
import LoginView from './LoginView.vue'

vi.mock('@/router', () => ({ homePath: () => '/admin' }))
vi.mock('@/services/http', () => ({ api: { post: vi.fn(), get: vi.fn() } }))

async function mountAt(path: string) {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/login', name: 'login', component: LoginView },
      { path: '/admin', name: 'overview', component: { template: '<p>overview</p>' } },
      { path: '/admin/invoices', name: 'invoices', component: { template: '<p>invoices</p>' } },
    ],
  })
  await router.push(path)
  await router.isReady()
  const view = mount(LoginView, { global: { plugins: [router] }, attachTo: document.body })
  return { view, router }
}

describe('LoginView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    sessionStorage.clear()
    localStorage.clear()
  })

  it('asks for both fields before calling the server', async () => {
    const auth = useAuthStore()
    const login = vi.spyOn(auth, 'login')
    const { view } = await mountAt('/login')

    await view.find('form').trigger('submit')

    expect(login).not.toHaveBeenCalled()
    expect(view.text()).toContain('Enter your email.')
    expect(view.text()).toContain('Enter your password.')
    expect(view.find('#email').attributes('aria-invalid')).toBe('true')
    view.unmount()
  })

  it('shows the server message and clears the password when sign-in fails', async () => {
    const auth = useAuthStore()
    vi.spyOn(auth, 'login').mockRejectedValue(new ApiError(401, 'Unauthorized', 'Email or password didn\'t match.'))
    const { view } = await mountAt('/login')

    await view.find('#email').setValue('ayesha.raza@example.com')
    await view.find('#password').setValue('wrong')
    await view.find('form').trigger('submit')
    await flushPromises()

    expect(view.find('[role="alert"]').text()).toBe('Email or password didn\'t match.')
    expect((view.find('#password').element as HTMLInputElement).value).toBe('')
    view.unmount()
  })

  it('signs in and returns to the page the admin was trying to open', async () => {
    const auth = useAuthStore()
    const login = vi.spyOn(auth, 'login').mockResolvedValue({} as never)
    const { view, router } = await mountAt('/login?redirect=/admin/invoices')

    await view.find('#email').setValue('ayesha.raza@example.com')
    await view.find('#password').setValue('secret')
    await view.find('form').trigger('submit')
    await flushPromises()

    expect(login).toHaveBeenCalledWith('ayesha.raza@example.com', 'secret', false)
    expect(router.currentRoute.value.fullPath).toBe('/admin/invoices')
    view.unmount()
  })

  it('ignores a redirect to another site', async () => {
    const auth = useAuthStore()
    vi.spyOn(auth, 'login').mockResolvedValue({} as never)
    const { view, router } = await mountAt('/login?redirect=//evil.example')

    await view.find('#email').setValue('ayesha.raza@example.com')
    await view.find('#password').setValue('secret')
    await view.find('form').trigger('submit')
    await flushPromises()

    expect(router.currentRoute.value.fullPath).toBe('/admin')
    view.unmount()
  })

  it('explains why the admin is back on the sign-in page after a session ends', async () => {
    const { view } = await mountAt('/login?expired=1')
    expect(view.text()).toContain('Your session ended')
    view.unmount()
  })

  it('shows and hides the password', async () => {
    const { view } = await mountAt('/login')
    const toggle = view.find('button[aria-label="Show password"]')

    await toggle.trigger('click')

    expect(view.find('#password').attributes('type')).toBe('text')
    expect(view.find('button[aria-label="Hide password"]').exists()).toBe(true)
    view.unmount()
  })
})
