import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { createMemoryHistory, createRouter, type HistoryState } from 'vue-router'
import AccountLockedView from './AccountLockedView.vue'

async function mountWith(state?: HistoryState) {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/login', name: 'login', component: { template: '<p>sign in</p>' } },
      { path: '/locked', name: 'account-locked', component: AccountLockedView },
    ],
  })
  await router.push({ name: 'account-locked', state })
  await router.isReady()
  return mount(AccountLockedView, { global: { plugins: [router] } })
}

describe('AccountLockedView', () => {
  it('explains a lock after too many wrong passwords', async () => {
    const view = await mountWith({ reason: 'TooManyAttempts', email: 'ayesha.raza@example.com' })

    expect(view.find('h1').text()).toBe('Your account is locked')
    expect(view.find('[data-test="reason"]').text()).toContain('5 wrong passwords in a row')
    expect(view.find('[data-test="email"]').text()).toBe('ayesha.raza@example.com')
    expect(view.text()).toContain('Someone may be guessing your password.')
    expect(view.text()).toContain('Resetting your password won\'t unlock the account.')
  })

  it('explains a lock made by an admin', async () => {
    const view = await mountWith({ reason: 'LockedByAdmin', email: 'omar.haddad@example.com' })

    expect(view.find('[data-test="reason"]').text()).toContain('An admin turned off sign-in')
    expect(view.text()).toContain('The admin who locked it can tell you.')
    expect(view.text()).not.toContain('guessing your password')
  })

  it('falls back to a general message when opened directly', async () => {
    const view = await mountWith()

    expect(view.find('[data-test="reason"]').text()).toBe('Sign-in is turned off for this account until an admin unlocks it.')
    expect(view.find('[data-test="email"]').exists()).toBe(false)
  })

  it('links back to sign in', async () => {
    const view = await mountWith({ reason: 'TooManyAttempts', email: 'a@example.com' })

    expect(view.find('a').attributes('href')).toBe('/login')
  })
})
