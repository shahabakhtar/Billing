<script setup lang="ts">
import type { Role, RoleListState } from '@/services/roles'
import { Ellipsis, Plus } from '@lucide/vue'
import { computed, onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { tableColumns } from '@/components/data/columns'
import ListTable from '@/components/data/ListTable.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Permissions } from '@/lib/permissions'
import { getPermissionGroups, listRoles } from '@/services/roles'
import { useAuthStore } from '@/stores/auth'
import DeleteRoleDialog from '../components/dialogs/DeleteRoleDialog.vue'
import RoleTile from '../components/RoleTile.vue'

const auth = useAuthStore()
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

function permissionText(count: number) {
  return permissionTotal.value ? `${count} of ${permissionTotal.value}` : String(count)
}

function toRow(role: Role) {
  const isMine = role.id === auth.user?.roleId
  const locked = role.isSuper || isMine
  return {
    ...role,
    isMine,
    admins: adminText(role.userCount),
    openLabel: locked || !canUpdate.value ? 'View role' : 'Edit role',
    deletable: canDelete.value && !locked && role.userCount === 0,
    note: noteFor(role, isMine),
  }
}

async function fetchRows(state: RoleListState) {
  const page = await listRoles(state)
  return { ...page, items: page.items.map(toRow) }
}

const { TableColumn, TableActions } = tableColumns<ReturnType<typeof toRow>>()
const table = ref<{ reload: () => Promise<void> } | null>(null)

const deleting = ref<Role | null>(null)

function afterDelete() {
  deleting.value = null
  table.value?.reload()
}
</script>

<template>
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

  <ListTable
    ref="table"
    label="Roles"
    :noun="['role', 'roles']"
    :fetch="fetchRows"
    storage-key="roles"
    search-placeholder="Search name or description"
  >
    <TableColumn field="name" label="Role">
      <template #default="{ row }">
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
    </TableColumn>
    <TableColumn field="admins" label="Admins" class="whitespace-nowrap" />
    <TableColumn field="permissionCount" label="Permissions" class="whitespace-nowrap">
      <template #default="{ row }">
        {{ permissionText(row.permissionCount) }}
      </template>
    </TableColumn>
    <TableActions>
      <template #default="{ row }">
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
    </TableActions>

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
          <span>{{ permissionText(row.permissionCount) }} permissions</span>
        </span>
      </RouterLink>
    </template>

    <template #empty="{ filtered, search, clearFilters }">
      <EmptyState v-if="filtered" :title="`No role matches &quot;${search}&quot;`" description="Search looks at role names and descriptions.">
        <Button variant="outline" @click="clearFilters">
          Clear search
        </Button>
      </EmptyState>
      <EmptyState v-else title="No roles yet" />
    </template>
  </ListTable>

    <DeleteRoleDialog :role="deleting" @cancel="deleting = null" @deleted="afterDelete" />
</template>
