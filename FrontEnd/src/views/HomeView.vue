<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { toast } from 'vue-sonner'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { toApiError } from '@/lib/api'
import { api } from '@/services/http'

type ApiState = 'checking' | 'online' | 'offline'

const state = ref<ApiState>('checking')

async function checkApi() {
  state.value = 'checking'
  try {
    await api.get<string>('/health')
    state.value = 'online'
  }
  catch (error) {
    state.value = 'offline'
    const apiError = toApiError(error)
    toast.error(apiError.title, { description: apiError.message })
  }
}

onMounted(checkApi)
</script>

<template>
  <main class="flex min-h-svh items-center justify-center p-6">
    <Card class="w-full max-w-md">
      <CardHeader>
        <CardTitle>Billing</CardTitle>
        <CardDescription>Admin portal. Sign-in arrives in the next step (F02).</CardDescription>
      </CardHeader>
      <CardContent class="flex items-center justify-between gap-4">
        <div class="flex items-center gap-2 text-sm">
          <span>API</span>
          <Badge v-if="state === 'online'">Online</Badge>
          <Badge v-else-if="state === 'offline'" variant="destructive">Offline</Badge>
          <Badge v-else variant="secondary">Checking…</Badge>
        </div>
        <Button variant="outline" size="sm" :disabled="state === 'checking'" @click="checkApi">
          Check again
        </Button>
      </CardContent>
    </Card>
  </main>
</template>
