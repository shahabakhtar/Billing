<script setup lang="ts">
import { CircleAlert, KeyRound, LockKeyhole, Shield, User, UserPlus } from '@lucide/vue'
import { computed } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { Button } from '@/components/ui/button'
import AuthLayout from '@/layouts/AuthLayout.vue'
import { readLockedState } from '@/lib/lockout'

// The sign-in page passes the reason and email in history state, so they survive a reload but never reach the URL.
const router = useRouter()
const locked = readLockedState(router.options.history.state)

const reasonText = computed(() => {
  switch (locked.reason) {
    case 'TooManyAttempts':
      return 'There were 5 wrong passwords in a row, so sign-in is turned off to protect the account. It stays off until an admin unlocks it.'
    case 'LockedByAdmin':
      return 'An admin turned off sign-in for this account. Your data and settings are kept as they were.'
    default:
      return 'Sign-in is turned off for this account until an admin unlocks it.'
  }
})
</script>

<template>
  <AuthLayout>
    <section aria-labelledby="locked-title" class="w-full max-w-[440px] rounded-xl border bg-card shadow-xs">
      <div class="flex flex-col items-start gap-3.5 border-b border-line-soft px-6 pt-7 pb-5">
        <div class="flex size-12 items-center justify-center rounded-xl border border-danger bg-danger-soft text-danger">
          <LockKeyhole class="size-[22px]" aria-hidden="true" />
        </div>
        <div class="flex flex-col gap-1.5">
          <h1 id="locked-title" class="text-2xl font-semibold tracking-[-0.015em]">
            Your account is locked
          </h1>
          <p class="text-sm leading-relaxed text-muted-foreground" data-test="reason">
            {{ reasonText }}
          </p>
        </div>
        <span
          v-if="locked.email"
          class="inline-flex items-center gap-1.5 rounded-md border px-2.5 py-0.5 text-[13px] font-medium text-muted-foreground"
          data-test="email"
        >
          <User class="size-[13px]" aria-hidden="true" />
          {{ locked.email }}
        </span>
      </div>

      <div class="flex flex-col gap-3.5 px-6 py-5">
        <h2 class="text-[15px] font-semibold">
          To get back in
        </h2>
        <ul class="flex flex-col gap-3 text-sm leading-normal">
          <li class="flex gap-2.5">
            <UserPlus class="mt-0.5 size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
            <span>Ask an owner, or an admin who manages users, to unlock your account. You can sign in as soon as they do.</span>
          </li>
          <li v-if="locked.reason === 'TooManyAttempts'" class="flex gap-2.5">
            <Shield class="mt-0.5 size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
            <span>If these weren't your attempts, tell them. Someone may be guessing your password.</span>
          </li>
          <li v-if="locked.reason === 'LockedByAdmin'" class="flex gap-2.5">
            <CircleAlert class="mt-0.5 size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
            <span>Not sure why? The admin who locked it can tell you.</span>
          </li>
          <li class="flex gap-2.5">
            <KeyRound class="mt-0.5 size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
            <span>Resetting your password won't unlock the account. Only an admin can.</span>
          </li>
        </ul>
      </div>

      <div class="border-t border-line-soft px-6 py-4">
        <Button as-child size="lg" class="w-full">
          <RouterLink :to="{ name: 'login' }">
            Back to sign in
          </RouterLink>
        </Button>
      </div>
    </section>
  </AuthLayout>
</template>
