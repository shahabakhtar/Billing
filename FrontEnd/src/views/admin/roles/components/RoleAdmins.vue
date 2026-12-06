<script setup lang="ts">
import type { DataColumn } from '@/components/data/columns'
import type { AdminUser } from '@/services/adminUsers'
import { computed, ref, watch } from 'vue'
import { ApiError } from '@/api/errors'
import DataTable from '@/components/data/DataTable.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import UserIdentity from '@/components/display/UserIdentity.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import { formatRecent } from '@/lib/format'
import { listAdminUsersWithRole } from '@/services/adminUsers'
import { useAuthStore } from '@/stores/auth'
import { statusTone } from '../../users/listQuery'

const LIMIT = 50

const props = defineProps<{ roleId: string }>()

const auth = useAuthStore()
const admins = ref<AdminUser[]>([])
const total = ref(0)
const loading = ref(true)
const loaded = ref(false)
const error = ref<string | null>(null)

watch(() => props.roleId, async (roleId) => {
  loading.value = true
  error.value = null
  try {
    const page = await listAdminUsersWithRole(roleId, LIMIT)
    admins.value = page.items
    total.value = page.totalItems
    loaded.value = true
  }
  catch (failure) {
    error.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
  }
  finally {
    loading.value = false
  }
}, { immediate: true })

const columns: DataColumn[] = [
  { key: 'name', label: 'Name' },
  { key: 'status', label: 'Status' },
  { key: 'lastSignIn', label: 'Last sign-in', class: 'text-muted-foreground' },
]

const rows = computed(() => admins.value.map(user => ({
  ...user,
  name: user.fullName || user.email,
  isYou: user.id === auth.user?.id,
  lastSignIn: user.lastLogin ? formatRecent(user.lastLogin) : 'Not signed in yet',
})))
</script>

<template>
  <AppAlert v-if="error" variant="danger" :title="`Couldn't load the admins. ${error}`" class="m-4" />
  <DataTable v-else label="Admins with this role" :columns="columns" :rows="rows" :loading="loading" :loaded="loaded" :skeleton-rows="3">
    <template #cell-name="{ row }">
      <UserIdentity :name="row.name" :email="row.email" :first-name="row.firstName" :last-name="row.lastName" :avatar="row.avatar" :you="row.isYou" />
    </template>
    <template #cell-status="{ row }">
      <span class="inline-flex items-center gap-2">
        <StatusDot :tone="statusTone[row.status]" />
        {{ row.status }}
      </span>
    </template>
    <template #mobile="{ row }">
      <div class="flex flex-col gap-2">
        <UserIdentity :name="row.name" :email="row.email" :first-name="row.firstName" :last-name="row.lastName" :avatar="row.avatar" :you="row.isYou" />
        <div class="flex flex-wrap items-center gap-x-3.5 gap-y-1.5 pl-[46px] text-[13px] text-muted-foreground">
          <span class="inline-flex items-center gap-2 text-foreground">
            <StatusDot :tone="statusTone[row.status]" />
            {{ row.status }}
          </span>
          <span>{{ row.lastSignIn }}</span>
        </div>
      </div>
    </template>
  </DataTable>
  <p v-if="loaded && total > admins.length" class="border-t border-line-soft px-5 py-3 text-[13px] text-muted-foreground">
    Showing the first {{ admins.length }} of {{ total }} admins.
  </p>
</template>
