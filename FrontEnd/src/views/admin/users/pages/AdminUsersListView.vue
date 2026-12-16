<script setup lang="ts">
import type { ListFilter } from '@/components/data/types'
import type { AdminUser, AdminUserListState } from '@/services/adminUsers'
import { Plus } from '@lucide/vue'
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import { tableColumns } from '@/components/data/columns'
import ListTable from '@/components/data/ListTable.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import UserIdentity from '@/components/display/UserIdentity.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Button } from '@/components/ui/button'
import { formatRecent } from '@/lib/date'
import { Permissions } from '@/lib/permissions'
import { listAdminUsers } from '@/services/adminUsers'
import { useAuthStore } from '@/stores/auth'
import { statusNote, statusOptions, statusTone } from '../userStatus'

const auth = useAuthStore()
const canCreate = computed(() => auth.can(Permissions.UsersCreate))

const filters: ListFilter[] = [{ key: 'status', label: 'Status', options: statusOptions }]

function toRow(user: AdminUser) {
  return {
    ...user,
    name: user.fullName || user.email,
    isYou: user.id === auth.user?.id,
    role: user.roleName || 'No role',
    note: statusNote(user),
    lastSignIn: user.lastLogin ? formatRecent(user.lastLogin) : 'Not signed in yet',
    phone: user.phoneNumber || '—',
  }
}

async function fetchRows(state: AdminUserListState) {
  const page = await listAdminUsers(state)
  return { ...page, items: page.items.map(toRow) }
}

const { TableColumn } = tableColumns<ReturnType<typeof toRow>>()
</script>

<template>
  <PageHeader
    title="Admin users"
    description="People who can sign in to this admin portal. New admins get an email invitation and set their own password."
  >
    <template v-if="canCreate" #actions>
      <Button as-child>
        <RouterLink :to="{ name: 'admin-user-create' }" data-test="create-admin">
          <Plus aria-hidden="true" />
          Create admin
        </RouterLink>
      </Button>
    </template>
  </PageHeader>

  <ListTable
    label="Admin users"
    :noun="['admin user', 'admin users']"
    :fetch="fetchRows"
    :filters="filters"
    storage-key="adminUsers"
    search-placeholder="Search name, email or phone"
  >
    <TableColumn field="name" label="Name" sortable>
      <template #default="{ row }">
        <RouterLink :to="{ name: 'admin-user', params: { id: row.id } }" class="rounded outline-none focus-visible:ring-2 focus-visible:ring-ring">
          <UserIdentity
            :name="row.name"
            :email="row.email"
            :first-name="row.firstName"
            :last-name="row.lastName"
            :avatar="row.avatar"
            :color="row.color"
            :you="row.isYou"
          />
        </RouterLink>
      </template>
    </TableColumn>
    <TableColumn field="role" label="Role" hideable />
    <TableColumn field="status" label="Status" hideable>
      <template #default="{ row }">
        <div class="flex flex-col gap-0.5">
          <span class="inline-flex items-center gap-2">
            <StatusDot :tone="statusTone[row.status]" />
            {{ row.status }}
          </span>
          <span v-if="row.note" class="pl-[15px] text-xs text-muted-foreground">{{ row.note }}</span>
        </div>
      </template>
    </TableColumn>
    <TableColumn field="lastLogin" label="Last sign-in" sortable first-dir="desc" hideable class="text-muted-foreground">
      <template #default="{ row }">
        {{ row.lastSignIn }}
      </template>
    </TableColumn>
    <TableColumn field="phone" label="Phone" hidden-by-default class="text-muted-foreground" />

    <template #mobile="{ row }">
      <div class="flex flex-col gap-2">
        <UserIdentity
          :name="row.name"
          :email="row.email"
          :first-name="row.firstName"
          :last-name="row.lastName"
          :avatar="row.avatar"
          :color="row.color"
          :you="row.isYou"
        />
        <div class="flex flex-wrap items-center gap-x-3.5 gap-y-1.5 pl-[46px] text-[13px] text-muted-foreground">
          <span class="inline-flex items-center gap-2 text-foreground">
            <StatusDot :tone="statusTone[row.status]" />
            {{ row.status }}
          </span>
          <span>{{ row.role }}</span>
          <span>{{ row.lastLogin ? `Signed in ${row.lastSignIn}` : 'Never signed in' }}</span>
        </div>
      </div>
    </template>

    <template #empty="{ filtered, clearFilters }">
      <EmptyState
        v-if="filtered"
        title="No admin users match these filters"
        description="Search looks at names, email addresses and phone numbers."
      >
        <Button variant="outline" @click="clearFilters">
          Clear filters
        </Button>
      </EmptyState>
      <EmptyState v-else title="No admin users yet" />
    </template>
  </ListTable>
</template>
