<script setup lang="ts">
import type { DataColumn } from '@/components/data/columns'
import type { Role, RoleSort } from '@/services/roles'
import { Ellipsis, Plus, RefreshCw } from '@lucide/vue'
import { computed, onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import DataPagination from '@/components/data/DataPagination.vue'
import DataTable from '@/components/data/DataTable.vue'
import SearchInput from '@/components/data/SearchInput.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageContainer from '@/components/page/PageContainer.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { useListPage } from '@/composables/useListPage'
import { Permissions } from '@/lib/permissions'
import { getPermissionGroups, listRoles } from '@/services/roles'
import { useAuthStore } from '@/stores/auth'
import DeleteRoleDialog from '../components/DeleteRoleDialog.vue'
import RoleTile from '../components/RoleTile.vue'
import { pageSizes, roleListQuery } from '../helpers/listQuery'

const auth = useAuthStore()
const list = useListPage(roleListQuery, listRoles)
const { state, searchText, items, totalItems, totalPages, hasFilters, loading, loaded, error } = list

const canCreate = computed(() => auth.can(Permissions.RolesCreate))
const canUpdate = computed(() => auth.can(Permissions.RolesUpdate))
const canDelete = computed(() => auth.can(Permissions.RolesDelete))

// Only for "7 of 17"; without it the count shows on its own.
const permissionTotal = ref<number | null>(null)
onMounted(async () => {
  try {
    permissionTotal.value = (await getPermissionGroups()).reduce((sum, group) => sum + group.permissions.length, 0)
  }
  catch {
    permissionTotal.value = null
  }
})

const columns: DataColumn<RoleSort>[] = [
  { key: 'name', label: 'Role' },
  { key: 'admins', label: 'Admins', class: 'whitespace-nowrap' },
  { key: 'permissions', label: 'Permissions', class: 'whitespace-nowrap' },
  { key: 'actions', label: '', align: 'right' },
]

function adminText(count: number) {
  return count === 0 ? 'None' : `${count} ${count === 1 ? 'admin' : 'admins'}`
}

function noteFor(role: Role, isMine: boolean) {
  if (role.isSuper)
    return `${role.name} is the super admin role. It can't be edited or deleted.`
  if (isMine)
    return 'This is your role. Ask another admin to change or delete it.'
  if (!canUpdate.value && !canDelete.value)
    return 'You can view roles but not change them.'
  if (canDelete.value && role.userCount > 0)
    return `Can't be deleted while ${adminText(role.userCount)} ${role.userCount === 1 ? 'has' : 'have'} this role. Give them another role first.`
  return ''
}

const rows = computed(() => items.value.map((role) => {
  const isMine = role.id === auth.user?.roleId
  const locked = role.isSuper || isMine
  return {
    ...role,
    isMine,
    admins: adminText(role.userCount),
    permissions: permissionTotal.value ? `${role.permissionCount} of ${permissionTotal.value}` : String(role.permissionCount),
    openLabel: locked || !canUpdate.value ? 'View role' : 'Edit role',
    deletable: canDelete.value && !locked && role.userCount === 0,
    note: noteFor(role, isMine),
  }
}))

const deleting = ref<Role | null>(null)

function afterDelete() {
  deleting.value = null
  list.reload()
}
</script>

<template>
  <PageContainer>
    <PageHeader
      title="Roles and permissions"
      description="A role is a named set of permissions. Every admin has one role. Changes apply on their next click, without signing anyone out."
    >
      <template v-if="canCreate" #actions>
        <Button as-child>
          <RouterLink :to="{ name: 'role-create' }" data-test="create-role">
            <Plus aria-hidden="true" />
            Create role
          </RouterLink>
        </Button>
      </template>
    </PageHeader>

    <Card as="section" aria-label="Roles">
      <div class="flex flex-wrap items-center gap-2 border-b border-line-soft px-4 py-3">
        <SearchInput v-model="searchText" label="Search roles" placeholder="Search name or description" data-test="search" />
        <button
          v-if="hasFilters"
          type="button"
          class="h-9 px-1.5 text-[13px] font-medium text-muted-foreground underline underline-offset-3 hover:text-foreground"
          @click="list.clearFilters"
        >
          Clear search
        </button>
      </div>

      <AppAlert v-if="error" variant="danger" :title="`Couldn't load roles. ${error}`" class="m-4">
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

      <DataTable label="Roles" :columns="columns" :rows="rows" :loading="loading" :loaded="loaded">
        <template #cell-name="{ row }">
          <div class="flex min-w-[280px] items-center gap-3">
            <RoleTile :name="row.name" />
            <div class="flex min-w-0 flex-col gap-0.5">
              <span class="flex flex-wrap items-center gap-2">
                <RouterLink :to="{ name: 'role', params: { id: row.id } }" class="font-medium hover:underline">
                  {{ row.name }}
                </RouterLink>
                <Badge v-if="row.isSuper">Super admin</Badge>
                <Badge v-if="row.isMine" variant="outline">Your role</Badge>
              </span>
              <span v-if="row.description" class="text-[13px] leading-snug text-muted-foreground">{{ row.description }}</span>
            </div>
          </div>
        </template>
        <template #cell-actions="{ row }">
          <DropdownMenu>
            <DropdownMenuTrigger as-child>
              <Button variant="ghost" size="icon-sm" :aria-label="`Actions for ${row.name}`" data-test="row-menu">
                <Ellipsis />
              </Button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end" class="w-[250px] rounded-xl p-1.5">
              <DropdownMenuItem as-child class="rounded-lg px-2.5 py-2">
                <RouterLink :to="{ name: 'role', params: { id: row.id } }">
                  {{ row.openLabel }}
                </RouterLink>
              </DropdownMenuItem>
              <template v-if="row.deletable">
                <DropdownMenuSeparator />
                <DropdownMenuItem class="rounded-lg px-2.5 py-2" data-test="delete-role" @select="deleting = row">
                  Delete role
                </DropdownMenuItem>
              </template>
              <template v-if="row.note">
                <DropdownMenuSeparator />
                <p class="px-2.5 pt-1 pb-1.5 text-xs leading-normal text-muted-foreground">
                  {{ row.note }}
                </p>
              </template>
            </DropdownMenuContent>
          </DropdownMenu>
        </template>

        <template #mobile="{ row }">
          <RouterLink :to="{ name: 'role', params: { id: row.id } }" class="flex flex-col gap-2">
            <span class="flex flex-wrap items-center gap-3">
              <RoleTile :name="row.name" />
              <span class="flex-1 font-medium">{{ row.name }}</span>
              <Badge v-if="row.isSuper">Super admin</Badge>
              <Badge v-if="row.isMine" variant="outline">Your role</Badge>
            </span>
            <span class="flex gap-3.5 pl-12 text-[13px] text-muted-foreground tabular">
              <span>{{ row.admins }}</span>
              <span>{{ row.permissions }} permissions</span>
            </span>
          </RouterLink>
        </template>

        <template #empty>
          <template v-if="!error">
            <EmptyState v-if="hasFilters" :title="`No role matches &quot;${state.search}&quot;`" description="Search looks at role names and descriptions.">
              <Button variant="outline" @click="list.clearFilters">
                Clear search
              </Button>
            </EmptyState>
            <EmptyState v-else title="No roles yet" />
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
        :noun="['role', 'roles']"
        @update:page="page => list.update({ page })"
        @update:size="size => list.update({ size })"
      />
    </Card>

    <DeleteRoleDialog :role="deleting" @cancel="deleting = null" @deleted="afterDelete" />
  </PageContainer>
</template>
