<script setup lang="ts">
import { CircleAlert, Eye, EyeOff, LoaderCircle } from '@lucide/vue'
import { computed, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import FieldError from '@/components/FieldError.vue'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import AuthLayout from '@/layouts/AuthLayout.vue'
import { ApiError } from '@/api/errors'
import { type LockedState, lockReasonOf } from '@/lib/lockout'
import { homePath } from '@/router'
import { safeRedirect } from '@/router/guards'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()

const form = reactive({ email: '', password: '', remember: false })
const showPassword = ref(false)
const submitting = ref(false)
const submitted = ref(false)
const serverError = ref<string | null>(null)
// Shown under the alert only for a wrong password, where the lockout rule is what the admin needs to know.
const wrongPassword = ref(false)

const emailError = computed(() => submitted.value && !form.email.trim() ? 'Enter your email.' : '')
const passwordError = computed(() => submitted.value && !form.password ? 'Enter your password.' : '')
const emailInvalid = computed(() => !!emailError.value || wrongPassword.value)
const passwordInvalid = computed(() => !!passwordError.value || wrongPassword.value)
const sessionEnded = computed(() => route.query.expired === '1' && !serverError.value)

async function signIn() {
  submitted.value = true
  serverError.value = null
  wrongPassword.value = false
  if (emailError.value || passwordError.value)
    return

  submitting.value = true
  try {
    await auth.login(form.email, form.password, form.remember)
    await router.replace(safeRedirect(route.query.redirect) ?? homePath())
  }
  catch (error) {
    // The password is cleared after a refusal; that is not a missing field, so don't flag it as one.
    form.password = ''
    submitted.value = false
    const reason = lockReasonOf(error)
    if (reason) {
      const state: LockedState = { reason, email: form.email.trim() }
      await router.push({ name: 'account-locked', state: { ...state } })
      return
    }
    serverError.value = error instanceof ApiError ? error.message : 'Something went wrong. Please try again.'
    wrongPassword.value = error instanceof ApiError && error.status === 401 && error.message.startsWith('Email or password')
  }
  finally {
    submitting.value = false
  }
}
</script>

<template>
  <AuthLayout>
    <section aria-labelledby="sign-in-title" class="w-full max-w-[420px] rounded-xl border bg-card shadow-xs">
      <div class="flex flex-col gap-1 border-b border-line-soft px-6 pt-6 pb-[18px]">
        <h1 id="sign-in-title" class="text-2xl font-semibold tracking-[-0.015em]">
          Sign in
        </h1>
        <p class="text-sm text-muted-foreground">
          The admin portal for plans, organizations and invoices.
        </p>
      </div>

      <div class="flex flex-col gap-[18px] px-6 py-[22px]">
        <div
          v-if="serverError"
          role="alert"
          class="flex gap-2.5 rounded-xl border border-danger bg-danger-soft px-3.5 py-3 text-sm leading-normal"
        >
          <CircleAlert class="mt-0.5 size-[18px] shrink-0 text-danger" aria-hidden="true" />
          <div class="flex flex-col gap-0.5">
            <span class="font-semibold text-danger" data-test="server-error">{{ serverError }}</span>
            <span v-if="wrongPassword" class="text-[13px] text-muted-foreground">
              Check both and try again. After 5 wrong passwords in a row the account is locked until an admin unlocks it.
            </span>
          </div>
        </div>
        <div
          v-else-if="sessionEnded"
          role="status"
          class="rounded-xl border px-3.5 py-3 text-sm"
        >
          Your session ended. Sign in again to continue.
        </div>

        <form class="flex flex-col gap-4" novalidate @submit.prevent="signIn">
          <div class="flex flex-col gap-1.5">
            <Label for="email">Email</Label>
            <Input
              id="email"
              v-model="form.email"
              type="email"
              autocomplete="username"
              placeholder="you@company.com"
              class="h-11 text-base"
              :aria-invalid="emailInvalid ? 'true' : undefined"
              aria-describedby="email-error"
            />
            <FieldError v-if="emailError" id="email-error">
              {{ emailError }}
            </FieldError>
          </div>

          <div class="flex flex-col gap-1.5">
            <Label for="password">Password</Label>
            <div class="relative">
              <Input
                id="password"
                v-model="form.password"
                :type="showPassword ? 'text' : 'password'"
                autocomplete="current-password"
                class="h-11 pr-12 text-base"
                :aria-invalid="passwordInvalid ? 'true' : undefined"
                aria-describedby="password-error"
              />
              <Button
                type="button"
                variant="ghost"
                size="icon-sm"
                class="absolute top-1.5 right-1.5 text-muted-foreground"
                :aria-label="showPassword ? 'Hide password' : 'Show password'"
                :aria-pressed="showPassword"
                @click="showPassword = !showPassword"
              >
                <EyeOff v-if="showPassword" />
                <Eye v-else />
              </Button>
            </div>
            <FieldError v-if="passwordError" id="password-error">
              {{ passwordError }}
            </FieldError>
          </div>

          <div class="flex min-h-6 items-center gap-2.5">
            <Checkbox id="remember" v-model="form.remember" />
            <Label for="remember" class="font-normal text-muted-foreground">Keep me signed in for 30 days</Label>
          </div>

          <Button type="submit" size="lg" :disabled="submitting">
            <LoaderCircle v-if="submitting" class="animate-spin" aria-hidden="true" />
            {{ submitting ? 'Signing in…' : 'Sign in' }}
          </Button>
        </form>
      </div>

      <div class="border-t border-line-soft px-6 py-3.5 text-[13px] text-muted-foreground">
        Admin accounts are created by invitation. No account yet? Ask an owner to invite you.
      </div>
    </section>
  </AuthLayout>
</template>
