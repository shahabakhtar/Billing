<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import StatusDot from '@/components/display/StatusDot.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageContainer from '@/components/page/PageContainer.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { formatLongDate } from '@/lib/format'
import { checkHealth } from '@/services/system'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const route = useRoute()

type ApiState = 'checking' | 'online' | 'offline'
const apiState = ref<ApiState>('checking')

async function checkApi() {
  apiState.value = 'checking'
  try {
    await checkHealth()
    apiState.value = 'online'
  }
  catch {
    apiState.value = 'offline'
  }
}

onMounted(checkApi)

const today = formatLongDate(new Date())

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
const apiTone = { checking: 'neutral', online: 'success', offline: 'danger' } as const
</script>

<template>
  <PageContainer>
    <PageHeader title="Overview" :description="today" />

    <AppAlert v-if="denied" variant="attention" :icon="false" :title="`You don't have access to ${denied}.`">
      Ask an owner to change your role if you need it.
    </AppAlert>

    <div class="flex flex-wrap items-start gap-5">
      <Card as="section" aria-labelledby="welcome" class="flex-[3_1_460px]">
        <CardHeader>
          <CardTitle id="welcome" as="h2">
            Welcome, {{ auth.user?.firstName || auth.user?.fullName }}
          </CardTitle>
          <CardDescription>
            Figures for subscriptions, invoices and payments appear here as those parts of the portal are built.
          </CardDescription>
        </CardHeader>
        <CardContent class="flex flex-col gap-3">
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
        </CardContent>
        <CardFooter class="justify-between">
          <span class="flex items-center gap-2 text-sm">
            <StatusDot :tone="apiTone[apiState]" />
            API <span class="font-medium" data-test="api-state">{{ statusText[apiState] }}</span>
          </span>
          <Button variant="outline" size="sm" :disabled="apiState === 'checking'" @click="checkApi">
            Check again
          </Button>
        </CardFooter>
      </Card>

      <Card as="section" aria-labelledby="access" class="flex-[2_1_320px]">
        <CardHeader>
          <CardTitle id="access" as="h2">
            Your access
          </CardTitle>
          <CardAction>
            <span class="tabular rounded-md border px-2 py-px text-xs font-medium text-muted-foreground">
              {{ auth.user?.permissions.length ?? 0 }} permissions
            </span>
          </CardAction>
        </CardHeader>
        <ul v-if="access.length" class="flex flex-col px-5 py-2">
          <li v-for="row in access" :key="row.page" class="flex justify-between gap-3 border-b border-line-soft py-2.5 text-sm last:border-0">
            <span>{{ row.page }}</span>
            <span class="text-muted-foreground">{{ row.actions.join(', ') }}</span>
          </li>
        </ul>
        <EmptyState v-else title="Your role has no permissions yet" />
      </Card>
    </div>
  </PageContainer>
</template>
