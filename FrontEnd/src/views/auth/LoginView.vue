<script setup lang="ts">
import { LoaderCircle } from '@lucide/vue'
import { computed, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import AppAlert from '@/components/feedback/AppAlert.vue'
import FormField from '@/components/form/FormField.vue'
import PasswordInput from '@/components/form/PasswordInput.vue'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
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
const submitting = ref(false)
const submitted = ref(false)
const serverError = ref<string | null>(null)
// Shown under the alert only for a wrong password, where the lockout rule is what the admin needs to know.
const wrongPassword = ref(false)

const emailError = computed(() => submitted.value && !form.email.trim() ? 'Enter your email.' : '')
const passwordError = computed(() => submitted.value && !form.password ? 'Enter your password.' : '')
// A wrong password marks both fields: the server doesn't say which of the two was wrong.
const invalid = (fieldError: string) => (fieldError || wrongPassword.value ? 'true' as const : undefined)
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
    <Card as="section" aria-labelledby="sign-in-title" class="w-full max-w-[420px]">
      <CardHeader class="gap-y-1 px-6 pt-6 pb-[18px]">
        <CardTitle id="sign-in-title" as="h1" class="text-2xl tracking-[-0.015em]">
          Sign in
        </CardTitle>
        <CardDescription class="text-sm">
          The admin portal for plans, organizations and invoices.
        </CardDescription>
      </CardHeader>

      <CardContent class="flex flex-col gap-[18px] px-6 py-[22px]">
        <AppAlert v-if="serverError" variant="danger" :title="serverError">
          <template v-if="wrongPassword">
            Check both and try again. After 5 wrong passwords in a row the account is locked until an admin unlocks it.
          </template>
        </AppAlert>
        <AppAlert v-else-if="sessionEnded">
          Your session ended. Sign in again to continue.
        </AppAlert>

        <form class="flex flex-col gap-4" novalidate @submit.prevent="signIn">
          <FormField id="email" v-slot="field" label="Email" :error="emailError">
            <Input
              v-model="form.email"
              v-bind="field"
              :aria-invalid="invalid(emailError)"
              type="email"
              autocomplete="username"
              placeholder="you@company.com"
              class="h-11 text-base"
            />
          </FormField>

          <FormField id="password" v-slot="field" label="Password" :error="passwordError">
            <PasswordInput
              v-model="form.password"
              v-bind="field"
              :aria-invalid="invalid(passwordError)"
              autocomplete="current-password"
              class="h-11 text-base"
            />
          </FormField>

          <div class="flex min-h-6 items-center gap-2.5">
            <Checkbox id="remember" v-model="form.remember" />
            <Label for="remember" class="font-normal text-muted-foreground">Keep me signed in for 30 days</Label>
          </div>

          <Button type="submit" size="lg" :disabled="submitting">
            <LoaderCircle v-if="submitting" class="animate-spin" aria-hidden="true" />
            {{ submitting ? 'Signing in…' : 'Sign in' }}
          </Button>
        </form>
      </CardContent>

      <CardFooter class="px-6 py-3.5 text-[13px] text-muted-foreground">
        Admin accounts are created by invitation. No account yet? Ask an owner to invite you.
      </CardFooter>
    </Card>
  </AuthLayout>
</template>
