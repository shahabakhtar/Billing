<script setup lang="ts">
import type { DataColumn } from '@/components/data/columns'
import type { AdminUserSort } from '@/services/adminUsers'
import { Plus, RefreshCw } from '@lucide/vue'
import { computed } from 'vue'
import ColumnsMenu from '@/components/data/ColumnsMenu.vue'
import DataPagination from '@/components/data/DataPagination.vue'
import DataTable from '@/components/data/DataTable.vue'
import FilterSelect from '@/components/data/FilterSelect.vue'
import SearchInput from '@/components/data/SearchInput.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import UserIdentity from '@/components/display/UserIdentity.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { useListPage } from '@/composables/useListPage'
import { useTableColumns } from '@/composables/useTableColumns'
import { formatRecent } from '@/lib/format'
import { listAdminUsers } from '@/services/adminUsers'
import { Permissions } from '@/lib/permissions'
import { useAuthStore } from '@/stores/auth'
import { RouterLink } from 'vue-router'
import { adminUserListQuery, pageSizes, statusNote, statusOptions, statusTone } from './listQuery'

const auth = useAuthStore()
const canCreate = computed(() => auth.can(Permissions.UsersCreate))
const list = useListPage(adminUserListQuery, listAdminUsers)
const { state, searchText, items, totalItems, totalPages, hasFilters, loading, loaded, error } = list

const statusFilter = computed({
  get: () => state.value.filters.status,
  set: value => list.setFilter('status', value),
})

const columns: DataColumn<AdminUserSort>[] = [
  { key: 'name', label: 'Name', sort: 'name' },
  { key: 'role', label: 'Role', hideable: true },
  { key: 'status', label: 'Status', hideable: true },
  { key: 'lastLogin', label: 'Last sign-in', sort: 'lastLogin', hideable: true, class: 'text-muted-foreground' },
  { key: 'phone', label: 'Phone', hiddenByDefault: true, class: 'text-muted-foreground' },
]
const table = useTableColumns('billing.adminUsers.columns', columns)

const rows = computed(() => items.value.map(user => ({
  ...user,
  name: user.fullName || user.email,
  isYou: user.id === auth.user?.id,
  role: user.roleName || 'No role',
  note: statusNote(user),
  lastSignIn: user.lastLogin ? formatRecent(user.lastLogin) : 'Not signed in yet',
  phone: user.phoneNumber || '—',
})))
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

    <Card aria-label="Admin users list">
      <!-- Toolbar -->
      <div class="flex flex-wrap items-center justify-between gap-2 border-b border-line-soft px-4 py-3">
        <div class="flex flex-wrap items-center gap-2">
          <SearchInput v-model="searchText" label="Search admin users" placeholder="Search name, email or phone" data-test="search" />
          <FilterSelect v-model="statusFilter" label="Status" :options="statusOptions" data-test="status-filter" />
          <button
            v-if="hasFilters"
            type="button"
            class="h-9 px-1.5 text-[13px] font-medium text-muted-foreground underline underline-offset-3 hover:text-foreground"
            @click="list.clearFilters"
          >
            Clear filters
          </button>
        </div>
        <ColumnsMenu v-model="table.visibility.value" v-bind="table.menu" />
      </div>

      <AppAlert v-if="error" variant="danger" :title="`Couldn't load admin users. ${error}`" class="m-4">
        <template #action>
          <Tooltip>
            <TooltipTrigger as-child>
              <Button variant="ghost" size="icon-xs" aria-label="Try again" @click="list.reload">
                <RefreshCw />
              </Button>
            </TooltipTrigger>
            <TooltipContent>Try again</TooltipContent>
          </Tooltip>
        </template>
      </AppAlert>

      <DataTable
        label="Admin users"
        :columns="table.visible.value"
        :rows="rows"
        :loading="loading"
        :loaded="loaded"
        :sort="state.sort"
        :dir="state.dir"
        @sort="list.sortBy"
      >
        <template #cell-name="{ row }">
          <RouterLink :to="{ name: 'admin-user', params: { id: row.id } }" class="outline-none focus-visible:ring-2 focus-visible:ring-ring rounded">
            <UserIdentity
              :name="row.name"
              :email="row.email"
              :first-name="row.firstName"
              :last-name="row.lastName"
              :avatar="row.avatar"
              :you="row.isYou"
            />
          </RouterLink>
        </template>
        <template #cell-status="{ row }">
          <div class="flex flex-col gap-0.5">
            <span class="inline-flex items-center gap-2">
              <StatusDot :tone="statusTone[row.status]" />
              {{ row.status }}
            </span>
            <span v-if="row.note" class="pl-[15px] text-xs text-muted-foreground">{{ row.note }}</span>
          </div>
        </template>
        <template #cell-lastLogin="{ row }">
          {{ row.lastSignIn }}
        </template>

        <template #mobile="{ row }">
          <div class="flex flex-col gap-2">
            <UserIdentity
              :name="row.name"
              :email="row.email"
              :first-name="row.firstName"
              :last-name="row.lastName"
              :avatar="row.avatar"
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

        <template #empty>
          <template v-if="!error">
            <EmptyState
              v-if="hasFilters"
              title="No admin users match these filters"
              description="Search looks at names, email addresses and phone numbers."
            >
              <Button variant="outline" @click="list.clearFilters">
                Clear filters
              </Button>
            </EmptyState>
            <EmptyState v-else title="No admin users yet" />
          </template>
        </template>
      </DataTable>

      <DataPagination
        v-if="loaded && totalItems > 0"
        :page="state.page"
        :total-pages="totalPages"
        :total-items="totalItems"
        :page-count="items.length"
        :size="state.size"
        :sizes="pageSizes"
        :noun="['admin user', 'admin users']"
        @update:page="page => list.update({ page })"
        @update:size="size => list.update({ size })"
      />
    </Card>
</template>
