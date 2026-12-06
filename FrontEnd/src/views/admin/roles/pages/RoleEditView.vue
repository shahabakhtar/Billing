<script setup lang="ts">
import type { PermissionGroup, Role, RoleDetails } from '@/services/roles'
import { Check, ChevronDown, ChevronLeft, Copy, LoaderCircle, Lock } from '@lucide/vue'
import { computed, nextTick, reactive, ref, watch } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import AppAlert from '@/components/feedback/AppAlert.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import FormField from '@/components/form/FormField.vue'
import PageContainer from '@/components/page/PageContainer.vue'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Input } from '@/components/ui/input'
import { Permissions } from '@/lib/permissions'
import { createRole, getPermissionGroups, getRole, listRoles, updateRole } from '@/services/roles'
import { useAuthStore } from '@/stores/auth'
import DeleteRoleDialog from '../components/DeleteRoleDialog.vue'
import PermissionPicker from '../components/PermissionPicker.vue'
import RoleAdmins from '../components/RoleAdmins.vue'
import RoleTile from '../components/RoleTile.vue'
import { differences, ordered, selectAll } from '../helpers/permissions'

const props = defineProps<{ id?: string }>()

const auth = useAuthStore()
const router = useRouter()

const isNew = computed(() => !props.id)
const groups = ref<PermissionGroup[]>([])
const role = ref<RoleDetails | null>(null)
const loading = ref(true)
const loadError = ref<string | null>(null)
const notFound = ref(false)

const form = reactive({ name: '', description: '', permissions: [] as string[] })
const saving = ref(false)
const submitted = ref(false)
const serverErrors = reactive({ name: '', permissions: '', other: '' })
const savedMessage = ref('')
const confirmingDelete = ref(false)

const permissionTotal = computed(() => groups.value.reduce((sum, group) => sum + group.permissions.length, 0))
const isMine = computed(() => !!role.value && role.value.id === auth.user?.roleId)
const locked = computed(() => !isNew.value && (!role.value || role.value.isSuper || isMine.value || !auth.can(Permissions.RolesUpdate)))
const canSeeAdmins = computed(() => auth.can(Permissions.UsersRead))
const showDelete = computed(() => !!role.value && !role.value.isSuper && !isMine.value && auth.can(Permissions.RolesDelete))

function fill(details: RoleDetails | null) {
  form.name = details?.name ?? ''
  form.description = details?.description ?? ''
  form.permissions = ordered(groups.value, details?.permissions ?? [])
}

async function load() {
  loading.value = true
  loadError.value = null
  notFound.value = false
  try {
    const [permissionGroups, details] = await Promise.all([
      getPermissionGroups(),
      props.id ? getRole(props.id) : Promise.resolve(null),
    ])
    groups.value = permissionGroups
    role.value = details
    fill(details)
  }
  catch (failure) {
    if (failure instanceof ApiError && failure.status === 404)
      notFound.value = true
    else
      loadError.value = failure instanceof ApiError ? failure.message : 'Something went wrong. Please try again.'
  }
  finally {
    loading.value = false
  }
}

watch(() => props.id, () => {
  savedMessage.value = router.options.history.state?.roleSaved === 'created'
    ? 'Role created. You can now pick it when you invite an admin.'
    : ''
  submitted.value = false
  Object.assign(serverErrors, { name: '', permissions: '', other: '' })
  load()
}, { immediate: true })

// в”Ђв”Ђ Changes and errors в”Ђв”Ђ
const changeCount = computed(() => {
  if (!role.value)
    return 0
  const details = form.name !== role.value.name || form.description !== role.value.description ? 1 : 0
  return details + differences(form.permissions, role.value.permissions)
})

const changeText = computed(() => {
  if (isNew.value) {
    const count = form.permissions.length
    return `${count} ${count === 1 ? 'permission' : 'permissions'} ticked`
  }
  return changeCount.value === 0
    ? 'No unsaved changes'
    : `${changeCount.value} unsaved ${changeCount.value === 1 ? 'change' : 'changes'}`
})

const nameError = computed(() => {
  if (submitted.value && !form.name.trim())
    return 'Enter a role name.'
  return serverErrors.name
})

watch(() => form.name, () => {
  serverErrors.name = ''
})
watch(() => form.permissions, () => {
  serverErrors.permissions = ''
})

function discard() {
  fill(role.value)
  submitted.value = false
  Object.assign(serverErrors, { name: '', permissions: '', other: '' })
}

async function save() {
  submitted.value = true
  savedMessage.value = ''
  Object.assign(serverErrors, { name: '', permissions: '', other: '' })
  if (!form.name.trim()) {
    await nextTick()
    document.getElementById('role-name')?.focus()
    return
  }

  saving.value = true
  const request = { name: form.name.trim(), description: form.description.trim(), permissions: form.permissions }
  try {
    if (isNew.value) {
      const created = await createRole(request)
      await router.replace({ name: 'role', params: { id: created.id }, state: { roleSaved: 'created' } })
      return
    }
    role.value = await updateRole(props.id!, request)
    fill(role.value)
    submitted.value = false
    savedMessage.value = 'Changes saved. Admins with this role get them on their next click.'
  }
  catch (failure) {
    const error = failure instanceof ApiError ? failure : null
    const keyed = (key: string) => error?.errors.find(item => String(item.key ?? '').toLowerCase() === key)?.message ?? ''
    serverErrors.name = keyed('name')
    serverErrors.permissions = keyed('permissions')
    if (!serverErrors.name && !serverErrors.permissions)
      serverErrors.other = error?.message ?? 'Something went wrong. Please try again.'
    if (serverErrors.name) {
      await nextTick()
      document.getElementById('role-name')?.focus()
    }
  }
  finally {
    saving.value = false
  }
}

// в”Ђв”Ђ Copy from a role в”Ђв”Ђ
const copySources = ref<Role[] | null>(null)
const copyError = ref('')

async function loadCopySources(open: boolean) {
  if (!open || copySources.value)
    return
  copyError.value = ''
  try {
    const page = await listRoles({ search: '', filters: {}, sort: 'name', dir: 'asc', page: 1, size: 100 })
    copySources.value = page.items.filter(item => item.id !== props.id)
  }
  catch (failure) {
    copyError.value = failure instanceof ApiError ? failure.message : 'Couldn\'t load the roles.'
  }
}

async function copyFrom(source: Role) {
  try {
    const details = await getRole(source.id)
    form.permissions = ordered(groups.value, details.permissions)
    toast.success(`Copied the permissions of ${source.name}`)
  }
  catch (failure) {
    toast.error(failure instanceof ApiError ? failure.message : 'Couldn\'t copy the permissions.')
  }
}

// в”Ђв”Ђ Header text в”Ђв”Ђ
const title = computed(() => (isNew.value ? 'Create role' : role.value?.name ?? 'Role'))
const meta = computed(() => {
  if (isNew.value)
    return 'Name the role and tick what it can do. You give it to admins from the role picker.'
  if (!role.value)
    return ''
  const admins = role.value.userCount
  return `${admins} ${admins === 1 ? 'admin' : 'admins'} В· ${role.value.permissions.length} of ${permissionTotal.value} permissions`
})

const lockNote = computed(() => {
  if (!role.value || isNew.value)
    return null
  if (role.value.isSuper) {
    return {
      title: `${role.value.name} can't be edited or deleted`,
      text: 'It is the super admin role and always has every permission, including ones added later.',
    }
  }
  if (isMine.value) {
    return {
      title: 'This is your role',
      text: 'You can\'t edit or delete the role you have. Ask another admin with role permissions to change it.',
    }
  }
  if (!auth.can(Permissions.RolesUpdate))
    return { title: 'You can view this role', text: 'Changing roles needs the Update Roles permission.' }
  return null
})

const deleteHint = computed(() => {
  const admins = role.value?.userCount ?? 0
  return admins > 0
    ? `A role that admins still have can't be deleted. Give its ${admins} ${admins === 1 ? 'admin' : 'admins'} another role first.`
    : 'No admin has this role, so you can delete it.'
})

async function afterDelete() {
  confirmingDelete.value = false
  await router.push({ name: 'roles' })
}
</script>

<template>
  <PageContainer>
    <RouterLink :to="{ name: 'roles' }" class="inline-flex w-fit items-center gap-1.5 text-[13px] font-medium text-muted-foreground hover:text-foreground">
      <ChevronLeft class="size-3.5" aria-hidden="true" />
      Back to roles
    </RouterLink>

    <div v-if="loading" class="flex flex-col gap-5" aria-busy="true">
      <div class="flex items-center gap-4">
        <span class="size-14 animate-pulse rounded-xl bg-muted" />
        <span class="h-6 w-48 animate-pulse rounded bg-muted" />
      </div>
      <span class="h-48 animate-pulse rounded-xl bg-muted" />
      <span class="h-80 animate-pulse rounded-xl bg-muted" />
    </div>

    <EmptyState v-else-if="notFound" title="This role doesn't exist" description="It may have been deleted.">
      <Button variant="outline" as-child>
        <RouterLink :to="{ name: 'roles' }">
          Back to roles
        </RouterLink>
      </Button>
    </EmptyState>

    <AppAlert v-else-if="loadError" variant="danger" :title="`Couldn't load the role. ${loadError}`">
      <template #action>
        <Button variant="outline" size="sm" @click="load">
          Try again
        </Button>
      </template>
    </AppAlert>

    <template v-else>
      <div class="flex min-w-0 items-center gap-4">
        <RoleTile :name="isNew ? '+' : title" size="lg" />
        <div class="flex min-w-0 flex-col gap-1">
          <div class="flex flex-wrap items-center gap-2.5">
            <h1 class="text-[22px] font-semibold tracking-[-0.015em] md:text-[26px]" data-test="title">
              {{ title }}
            </h1>
            <Badge v-if="role?.isSuper">Super admin</Badge>
            <Badge v-if="isMine" variant="outline">Your role</Badge>
          </div>
          <span class="text-sm text-muted-foreground tabular">{{ meta }}</span>
        </div>
      </div>

      <AppAlert v-if="lockNote" variant="attention" :icon="Lock" :title="lockNote.title" data-test="lock-note">
        {{ lockNote.text }}
      </AppAlert>

      <AppAlert v-if="savedMessage" :icon="Check" data-test="saved">
        {{ savedMessage }}
      </AppAlert>

      <AppAlert v-if="serverErrors.other" variant="danger" :title="serverErrors.other" />

      <form class="flex flex-col gap-5" novalidate @submit.prevent="save">
        <Card as="section" aria-labelledby="role-details-title">
          <CardHeader>
            <CardTitle id="role-details-title" as="h2">
              Details
            </CardTitle>
            <CardDescription>Shown in the role picker when someone invites or edits an admin.</CardDescription>
          </CardHeader>
          <div class="flex flex-col gap-4 px-5 py-4">
            <FormField id="role-name" v-slot="field" label="Role name" :error="nameError">
              <Input
                v-model="form.name"
                v-bind="field"
                :readonly="locked"
                maxlength="100"
                placeholder="For example, Collections"
                data-test="name"
              />
            </FormField>
            <FormField id="role-description" v-slot="field" label="Description" optional>
              <textarea
                v-model="form.description"
                v-bind="field"
                :readonly="locked"
                rows="2"
                maxlength="500"
                placeholder="What this role is for, in one sentence"
                class="min-h-[64px] w-full resize-y rounded-lg border border-input bg-card px-3 py-2.5 text-base outline-none placeholder:text-muted-foreground hover:border-c2 focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/20 md:text-sm"
              />
            </FormField>
          </div>
        </Card>

        <Card as="section" aria-labelledby="role-permissions-title">
          <CardHeader class="items-center">
            <CardTitle id="role-permissions-title" as="h2">
              Permissions
            </CardTitle>
            <CardDescription>
              {{ locked ? 'What admins with this role can see and do.' : 'Grouped by page. Changes apply to everyone with this role on their next click.' }}
            </CardDescription>
            <CardAction class="self-center">
              <Badge variant="outline" class="tabular" data-test="permission-count">
                {{ form.permissions.length }} of {{ permissionTotal }}
              </Badge>
            </CardAction>
          </CardHeader>

          <div v-if="!locked" class="flex flex-wrap items-center justify-between gap-2 border-b border-line-soft px-5 py-2.5">
            <span class="text-[13px] text-muted-foreground">Read comes first: the other actions of a page unlock once Read is ticked.</span>
            <div class="flex flex-wrap gap-2">
              <DropdownMenu v-if="isNew" @update:open="loadCopySources">
                <DropdownMenuTrigger as-child>
                  <Button type="button" variant="outline" size="sm" data-test="copy-from">
                    <Copy aria-hidden="true" />
                    Copy from a role
                    <ChevronDown aria-hidden="true" />
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end" class="w-[260px] rounded-xl p-1.5">
                  <DropdownMenuLabel class="flex flex-col gap-0.5 px-2.5 py-1.5">
                    <span class="text-[13px] font-semibold">Copy permissions from</span>
                    <span class="text-xs font-normal text-muted-foreground">Replaces what's ticked now.</span>
                  </DropdownMenuLabel>
                  <DropdownMenuSeparator />
                  <p v-if="copyError" class="px-2.5 py-2 text-xs text-danger">
                    {{ copyError }}
                  </p>
                  <p v-else-if="!copySources" class="px-2.5 py-2 text-xs text-muted-foreground">
                    Loading rolesвЂ¦
                  </p>
                  <DropdownMenuItem
                    v-for="source in copySources ?? []"
                    :key="source.id"
                    class="gap-2.5 rounded-lg px-2.5 py-1.5"
                    @select="copyFrom(source)"
                  >
                    <RoleTile :name="source.name" size="sm" />
                    <span class="flex-1 truncate">{{ source.name }}</span>
                    <span class="text-xs text-muted-foreground tabular">{{ source.permissionCount }}</span>
                  </DropdownMenuItem>
                </DropdownMenuContent>
              </DropdownMenu>
              <Button type="button" variant="outline" size="sm" data-test="select-all" @click="form.permissions = selectAll(groups)">
                Select all
              </Button>
              <Button type="button" variant="ghost" size="sm" data-test="clear-all" @click="form.permissions = []">
                Clear all
              </Button>
            </div>
          </div>

          <PermissionPicker v-model="form.permissions" :groups="groups" :readonly="locked" />

          <p v-if="serverErrors.permissions" class="px-5 pt-3 text-[13px] font-medium text-danger" role="alert">
            {{ serverErrors.permissions }}
          </p>

          <CardFooter v-if="!locked" class="border-t-0">
            <span class="text-[13px] text-muted-foreground tabular" data-test="changes">{{ changeText }}</span>
            <div class="ml-auto flex flex-wrap gap-2">
              <Button v-if="isNew" type="button" variant="outline" as-child>
                <RouterLink :to="{ name: 'roles' }">
                  Cancel
                </RouterLink>
              </Button>
              <Button v-else type="button" variant="outline" :disabled="changeCount === 0 || saving" data-test="discard" @click="discard">
                Discard changes
              </Button>
              <Button type="submit" :disabled="saving || (!isNew && changeCount === 0)" data-test="save">
                <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
                {{ isNew ? 'Create role' : 'Save changes' }}
              </Button>
            </div>
          </CardFooter>
        </Card>
      </form>

      <Card v-if="role" as="section" aria-labelledby="role-admins-title">
        <CardHeader>
          <CardTitle id="role-admins-title" as="h2">
            Admins with this role
          </CardTitle>
          <CardDescription>
            {{ role.isSuper ? 'There\'s always at least one super admin.' : 'To give one of them another role, open their page.' }}
          </CardDescription>
          <CardAction class="self-center">
            <Badge variant="outline" class="tabular">
              {{ role.userCount }}
            </Badge>
          </CardAction>
        </CardHeader>
        <EmptyState v-if="role.userCount === 0" title="No admins have this role" description="Pick it in the role picker when you invite an admin." />
        <RoleAdmins v-else-if="canSeeAdmins" :role-id="role.id" />
        <p v-else class="px-5 py-4 text-[13px] text-muted-foreground">
          Seeing who has this role needs the Read Users permission.
        </p>
        <CardFooter v-if="showDelete">
          <span class="text-[13px] text-muted-foreground">{{ deleteHint }}</span>
          <Button
            type="button"
            variant="outline"
            class="ml-auto"
            :disabled="role.userCount > 0"
            data-test="delete"
            @click="confirmingDelete = true"
          >
            Delete role
          </Button>
        </CardFooter>
      </Card>
    </template>

    <DeleteRoleDialog :role="confirmingDelete ? role : null" @cancel="confirmingDelete = false" @deleted="afterDelete" />
  </PageContainer>
</template>
