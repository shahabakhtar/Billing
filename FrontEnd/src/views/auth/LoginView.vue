<script setup lang="ts">
import { CircleAlert, Eye, EyeOff, LoaderCircle, Moon, Sun } from '@lucide/vue'
import { computed, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import BrandMark from '@/components/BrandMark.vue'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { useTheme } from '@/composables/useTheme'
import { ApiError } from '@/lib/api'
import { homePath } from '@/router'
import { safeRedirect } from '@/router/guards'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
const { isDark, toggleTheme } = useTheme()

const form = reactive({ email: '', password: '', remember: false })
const showPassword = ref(false)
const submitting = ref(false)
const submitted = ref(false)
const serverError = ref<string | null>(null)

const emailError = computed(() => submitted.value && !form.email.trim() ? 'Enter your email.' : '')
const passwordError = computed(() => submitted.value && !form.password ? 'Enter your password.' : '')
const sessionEnded = computed(() => route.query.expired === '1' && !serverError.value)

async function signIn() {
  submitted.value = true
  serverError.value = null
  if (emailError.value || passwordError.value)
    return

  submitting.value = true
  try {
    await auth.login(form.email, form.password, form.remember)
    await router.replace(safeRedirect(route.query.redirect) ?? homePath())
  }
  catch (error) {
    serverError.value = error instanceof ApiError ? error.message : 'Something went wrong. Please try again.'
    form.password = ''
  }
  finally {
    submitting.value = false
  }
}
</script>

<template>
  <div class="flex min-h-svh flex-col bg-background p-4">
    <header class="flex items-center justify-between gap-3 px-2 py-1">
      <div class="flex items-center gap-2.5">
        <BrandMark class="size-[26px]" />
        <span class="text-[17px] font-semibold">Billing</span>
      </div>
      <Button
        variant="outline"
        size="icon"
        class="rounded-full"
        :aria-label="isDark ? 'Switch to light theme' : 'Switch to dark theme'"
        @click="toggleTheme"
      >
        <Sun v-if="isDark" />
        <Moon v-else />
      </Button>
    </header>

    <main class="flex flex-1 flex-col items-center justify-center py-8">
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
            class="flex gap-2.5 rounded-xl border border-foreground px-3.5 py-3 text-sm"
          >
            <CircleAlert class="mt-0.5 size-[18px] shrink-0" aria-hidden="true" />
            <span class="font-medium">{{ serverError }}</span>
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
                :aria-invalid="emailError ? 'true' : undefined"
                aria-describedby="email-error"
              />
              <p v-if="emailError" id="email-error" class="text-[13px] font-medium">
                {{ emailError }}
              </p>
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
                  :aria-invalid="passwordError ? 'true' : undefined"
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
              <p v-if="passwordError" id="password-error" class="text-[13px] font-medium">
                {{ passwordError }}
              </p>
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
    </main>

    <footer class="py-2 text-center text-[13px] text-muted-foreground">
      Billing admin portal
    </footer>
  </div>
</template>
