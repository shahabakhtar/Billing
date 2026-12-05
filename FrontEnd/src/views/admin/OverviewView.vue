<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { Button } from '@/components/ui/button'
import { api } from '@/services/http'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const route = useRoute()

type ApiState = 'checking' | 'online' | 'offline'
const apiState = ref<ApiState>('checking')

async function checkApi() {
  apiState.value = 'checking'
  try {
    await api.get<string>('/health')
    apiState.value = 'online'
  }
  catch {
    apiState.value = 'offline'
  }
}

onMounted(checkApi)

const today = new Intl.DateTimeFormat('en-GB', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }).format(new Date())

const denied = computed(() => {
  const value = route.query.denied
  return typeof value === 'string' && value !== '1' ? value : value ? 'that page' : null
})

/** "read_plans" → Plans: Read. Groups the admin's permissions by page. */
const access = computed(() => {
  const groups = new Map<string, string[]>()
  for (const name of auth.user?.permissions ?? []) {
    const [action = '', ...rest] = name.split('_')
    const page = rest.join(' ')
    const pageLabel = page.charAt(0).toUpperCase() + page.slice(1)
    const actionLabel = action.charAt(0).toUpperCase() + action.slice(1)
    groups.set(pageLabel, [...(groups.get(pageLabel) ?? []), actionLabel])
  }
  return [...groups.entries()].sort(([a], [b]) => a.localeCompare(b)).map(([page, actions]) => ({ page, actions }))
})

const statusText = { checking: 'Checking…', online: 'Online', offline: 'Offline' } as const
</script>

<template>
  <div class="flex w-full max-w-[1240px] flex-col gap-5 px-4 pt-4 pb-8 md:px-7 md:pt-6 md:pb-10">
    <div class="flex flex-wrap items-end justify-between gap-3">
      <div>
        <h1 class="text-[22px] font-semibold tracking-[-0.015em] md:text-[26px]">
          Overview
        </h1>
        <p class="mt-1 text-sm text-muted-foreground">
          {{ today }}
        </p>
      </div>
    </div>

    <div v-if="denied" role="alert" class="rounded-xl border border-foreground bg-card px-[18px] py-3.5 text-sm">
      <span class="font-semibold">You don't have access to {{ denied }}.</span>
      <span class="text-muted-foreground"> Ask an owner to change your role if you need it.</span>
    </div>

    <div class="flex flex-wrap items-start gap-5">
      <section aria-labelledby="welcome" class="flex min-w-0 flex-[3_1_460px] flex-col rounded-xl border bg-card shadow-xs">
        <div class="border-b border-line-soft px-5 py-4">
          <h2 id="welcome" class="text-[15px] font-semibold">
            Welcome, {{ auth.user?.firstName || auth.user?.fullName }}
          </h2>
          <p class="mt-0.5 text-[13px] text-muted-foreground">
            Figures for subscriptions, invoices and payments appear here as those parts of the portal are built.
          </p>
        </div>
        <div class="flex flex-col gap-3 px-5 py-[18px]">
          <div class="flex items-center justify-between gap-3 text-sm">
            <span class="text-muted-foreground">Signed in as</span>
            <span class="font-medium">{{ auth.user?.email }}</span>
          </div>
          <div class="flex items-center justify-between gap-3 text-sm">
            <span class="text-muted-foreground">Role</span>
            <span class="font-medium">{{ auth.user?.roleName || 'No role' }}</span>
          </div>
          <div class="flex items-center justify-between gap-3 text-sm">
            <span class="text-muted-foreground">Session</span>
            <span class="font-medium">{{ auth.remember ? 'Kept for 30 days' : 'Ends when you close the browser' }}</span>
          </div>
        </div>
        <div class="flex flex-wrap items-center justify-between gap-2 border-t border-line-soft px-5 py-3">
          <span class="flex items-center gap-2 text-sm">
            <span
              :class="['size-[7px] rounded-full', apiState === 'online' ? 'bg-c1' : apiState === 'offline' ? 'bg-c1 ring-3 ring-c3' : 'ring-[1.5px] ring-c2 ring-inset']"
              aria-hidden="true"
            />
            API <span class="font-medium" data-test="api-state">{{ statusText[apiState] }}</span>
          </span>
          <Button variant="outline" size="sm" :disabled="apiState === 'checking'" @click="checkApi">
            Check again
          </Button>
        </div>
      </section>

      <section aria-labelledby="access" class="flex min-w-0 flex-[2_1_320px] flex-col rounded-xl border bg-card shadow-xs">
        <div class="flex items-center justify-between gap-3 border-b border-line-soft px-5 py-4">
          <h2 id="access" class="text-[15px] font-semibold">
            Your access
          </h2>
          <span class="tabular rounded-md border px-2 py-px text-xs font-medium text-muted-foreground">
            {{ auth.user?.permissions.length ?? 0 }} permissions
          </span>
        </div>
        <ul v-if="access.length" class="flex flex-col px-5 py-2">
          <li v-for="row in access" :key="row.page" class="flex justify-between gap-3 border-b border-line-soft py-2.5 text-sm last:border-0">
            <span>{{ row.page }}</span>
            <span class="text-muted-foreground">{{ row.actions.join(', ') }}</span>
          </li>
        </ul>
        <p v-else class="px-5 py-8 text-center text-sm text-muted-foreground">
          Your role has no permissions yet.
        </p>
      </section>
    </div>
  </div>
</template>
