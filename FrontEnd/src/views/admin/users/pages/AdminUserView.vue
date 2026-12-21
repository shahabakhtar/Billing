<script setup lang="ts">
import type { AdminUser, UpdateAdminUserRequest } from '@/services/adminUsers'
import { Ellipsis, LoaderCircle, Mail } from '@lucide/vue'
import { computed, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import UserAvatar from '@/components/display/UserAvatar.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import ConfirmDialog from '@/components/feedback/ConfirmDialog.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import ServerErrorState from '@/components/feedback/ServerErrorState.vue'
import FormField from '@/components/form/FormField.vue'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Input } from '@/components/ui/input'
import { formatDate, formatDateTime, formatRecent, toDate } from '@/lib/date'
import { Permissions } from '@/lib/permissions'
import { fieldErrors, pageError } from '@/lib/forms'
import {
  cancelInvitation,
  deleteAdminUser,
  getAdminUser,
  lockAdminUser,
  resendInvitation,
  unlockAdminUser,
  updateAdminUser,
} from '@/services/adminUsers'
import { useAuthStore } from '@/stores/auth'
import { RouterLink } from 'vue-router'
import ChangeRoleDialog from '../components/dialogs/ChangeRoleDialog.vue'
import { statusNote, statusTone } from '../userStatus'

const AVATAR_COLORS: { hex: string, label: string }[] = [
  { hex: '#2563EB', label: 'Blue' },
  { hex: '#4F46E5', label: 'Indigo' },
  { hex: '#7C3AED', label: 'Violet' },
  { hex: '#DB2777', label: 'Pink' },
  { hex: '#EA580C', label: 'Orange' },
  { hex: '#0D9488', label: 'Teal' },
  { hex: '#16A34A', label: 'Green' },
  { hex: '#475569', label: 'Slate' },
]

const props = defineProps<{ id: string }>()
const auth = useAuthStore()
const router = useRouter()

const user = ref<AdminUser | null>(null)
const loading = ref(true)
const notFound = ref(false)
const loadError = ref<string | null>(null)

// ── computed flags ──
const isMe = computed(() => user.value?.id === auth.user?.id)
const isSuper = computed(() => !!user.value?.isSuper)
const isLocked = computed(() => user.value?.status === 'Locked')
const isInvited = computed(() => user.value?.status === 'Invited')
const canEdit = computed(() => auth.can(Permissions.UsersUpdate))
const canDelete = computed(() => auth.can(Permissions.UsersDelete) && !isSuper.value)
const canChangeRole = computed(() => auth.can(Permissions.UsersUpdate) && !isMe.value && !isSuper.value)
const canLockUnlock = computed(() => auth.can(Permissions.UsersUpdate) && !isMe.value && !isSuper.value)
const canResendCancel = computed(() => auth.can(Permissions.UsersCreate) && isInvited.value)
const hasDestructive = computed(() => canResendCancel.value || canDelete.value)
const hasDropdown = computed(() => canChangeRole.value || canLockUnlock.value || canDelete.value || canResendCancel.value)

const inviteDaysLeft = computed(() => {
  const d = toDate(user.value?.inviteExpiresAt)
  if (!d) return null
  const diff = Math.ceil((d.getTime() - Date.now()) / 86_400_000)
  if (diff > 1) return `expires in ${diff} days`
  if (diff === 1) return 'expires tomorrow'
  if (diff === 0) return 'expires today'
  return `expired ${Math.abs(diff)} day${Math.abs(diff) !== 1 ? 's' : ''} ago`
})

// ── load ──
async function load() {
  loading.value = true
  notFound.value = false
  loadError.value = null
  try {
    user.value = await getAdminUser(props.id)
    fillForm(user.value)
  }
  catch (failure) {
    if (failure instanceof ApiError && failure.status === 404)
      notFound.value = true
    else
      loadError.value = pageError(failure, 'Could not load this admin.') ?? 'Could not load this admin.'
  }
  finally {
    loading.value = false
  }
}

watch(() => props.id, load, { immediate: true })

// ── edit profile ──
const editing = ref(false)
const saving = ref(false)
const submitted = ref(false)
const serverErrors = reactive({ firstName: '', email: '', other: '' })
const form = reactive({ firstName: '', lastName: '', email: '', phoneNumber: '', title: '', timeZone: '', color: '' })

function fillForm(u: AdminUser) {
  form.firstName = u.firstName
  form.lastName = u.lastName
  form.email = u.email
  form.phoneNumber = u.phoneNumber
  form.title = u.title
  form.timeZone = u.timeZone
  form.color = u.color
}

function startEdit() {
  if (user.value) fillForm(user.value)
  serverErrors.firstName = ''
  serverErrors.email = ''
  serverErrors.other = ''
  submitted.value = false
  editing.value = true
}

function discardEdit() {
  editing.value = false
}

const nameError = computed(() => {
  if (!submitted.value) return serverErrors.firstName
  if (!form.firstName.trim()) return 'Enter a first name.'
  return serverErrors.firstName
})

const emailError = computed(() => {
  if (!submitted.value) return serverErrors.email
  if (!form.email.trim()) return 'Enter an email address.'
  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email)) return 'Enter a valid email address.'
  return serverErrors.email
})

async function saveProfile() {
  submitted.value = true
  serverErrors.firstName = ''
  serverErrors.email = ''
  serverErrors.other = ''
  if (!form.firstName.trim() || !form.email.trim() || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email))
    return

  saving.value = true
  try {
    const req: UpdateAdminUserRequest = {
      firstName: form.firstName.trim(),
      lastName: form.lastName.trim(),
      email: form.email.trim(),
      phoneNumber: form.phoneNumber.trim() || undefined,
      title: form.title.trim() || undefined,
      timeZone: form.timeZone.trim() || undefined,
      color: form.color || undefined,
    }
    user.value = await updateAdminUser(props.id, req)
    editing.value = false
    toast.success('Profile updated')
  }
  catch (failure) {
    const fields = fieldErrors(failure)
    serverErrors.firstName = fields.firstName ?? fields.name ?? ''
    serverErrors.email = fields.email ?? ''
    serverErrors.other = pageError(failure, 'Something went wrong. Please try again.', ['firstName', 'name', 'email']) ?? ''
  }
  finally {
    saving.value = false
  }
}

// ── dialogs ──
const showLock = ref(false)
const showUnlock = ref(false)
const showDelete = ref(false)
const showChangeRole = ref(false)
const actionLoading = ref(false)
const actionError = ref<string | null>(null)

async function runAction(action: () => Promise<AdminUser | unknown>, onSuccess: (result?: AdminUser) => void) {
  actionLoading.value = true
  actionError.value = null
  try {
    const result = await action()
    onSuccess(result as AdminUser | undefined)
  }
  catch (failure) {
    actionError.value = pageError(failure, 'Something went wrong. Please try again.')
  }
  finally {
    actionLoading.value = false
  }
}

function openDialog(dialog: 'lock' | 'unlock' | 'delete' | 'changeRole') {
  actionError.value = null
  if (dialog === 'lock') showLock.value = true
  else if (dialog === 'unlock') showUnlock.value = true
  else if (dialog === 'delete') showDelete.value = true
  else if (dialog === 'changeRole') showChangeRole.value = true
}

function closeAll() {
  showLock.value = false
  showUnlock.value = false
  showDelete.value = false
  showChangeRole.value = false
}

async function confirmLock() {
  await runAction(() => lockAdminUser(props.id), (result) => {
    if (result) user.value = result
    toast.success(`${user.value?.firstName} locked`)
    showLock.value = false
  })
}

async function confirmUnlock() {
  await runAction(() => unlockAdminUser(props.id), (result) => {
    if (result) user.value = result
    toast.success(`${user.value?.firstName} unlocked`)
    showUnlock.value = false
  })
}

async function confirmDelete() {
  await runAction(() => deleteAdminUser(props.id), () => {
    toast.success(`${user.value?.fullName} deleted`)
    router.replace({ name: 'admin-users' })
  })
}

async function confirmResend() {
  actionError.value = null
  try {
    user.value = await resendInvitation(props.id)
    toast.success('Invitation resent')
  }
  catch (failure) {
    const message = pageError(failure, 'Could not resend invitation.')
    if (message) toast.error(message)
  }
}

async function confirmCancelInvite() {
  await runAction(() => cancelInvitation(props.id), () => {
    toast.success('Invitation cancelled')
    router.replace({ name: 'admin-users' })
  })
}

function onRoleChanged(roleName: string) {
  if (user.value) {
    user.value = { ...user.value, roleName }
  }
  showChangeRole.value = false
}
</script>

<template>
    <!-- not found -->
    <EmptyState
      v-if="notFound"
      data-test="empty"
      title="This admin doesn't exist"
      description="The link may be old, or the account may have been deleted."
    />

    <!-- load error -->
    <ServerErrorState v-else-if="loadError" :title="loadError" @retry="load" />

    <!-- loading skeleton — just spacing while fetching -->
    <div v-else-if="loading" class="h-24 animate-pulse rounded-xl bg-muted" />

    <template v-else-if="user">

      <!-- lock banner -->
      <AppAlert
        v-if="isLocked"
        variant="attention"
        title="Account locked"
        class="mb-5"
      >
        {{ statusNote(user) === 'After 5 wrong passwords' ? 'Locked after 5 wrong password attempts.' : 'Locked by an admin.' }}
        {{ user.lockedAt ? `Locked ${formatDate(user.lockedAt)}.` : '' }}
        {{ user.firstName }} can't sign in until unlocked.
      </AppAlert>

      <!-- identity header -->
      <div class="mb-5 flex items-start gap-4 border-b border-line-soft pb-5">
        <UserAvatar
          :first-name="user.firstName"
          :last-name="user.lastName"
          :email="user.email"
          :src="user.avatar"
          :color="user.color"
          size="lg"
        />
        <div class="min-w-0 flex-1">
          <div class="text-[18px] font-semibold leading-snug" data-test="user-name">{{ user.fullName || user.email }}</div>
          <div class="mt-0.5 text-[13.5px] text-muted-foreground">{{ user.email }}</div>
          <div class="mt-2 flex flex-wrap items-center gap-1.5">
            <Badge :variant="statusTone[user.status] === 'success' ? 'default' : 'outline'" class="gap-1.5" data-test="status-badge">
              <span
                class="size-[7px] rounded-full"
                :class="{
                  'bg-green-500': statusTone[user.status] === 'success',
                  'bg-red-500': statusTone[user.status] === 'danger',
                  'bg-amber-500': statusTone[user.status] === 'info',
                  'bg-muted-foreground': statusTone[user.status] === 'neutral',
                }"
              />
              {{ user.status }}
            </Badge>
            <Badge v-if="user.roleName" variant="outline" data-test="role-badge">{{ user.roleName }}</Badge>
            <Badge v-if="isSuper" variant="outline">Super admin</Badge>
            <Badge v-if="isMe" variant="outline" class="italic">Your account</Badge>
          </div>
        </div>

        <!-- actions (hidden while editing profile) -->
        <div v-if="!editing" class="flex shrink-0 items-center gap-2">
          <Button v-if="canEdit" variant="outline" size="sm" data-test="edit-btn" @click="startEdit">
            Edit profile
          </Button>
          <Button v-if="canResendCancel" variant="outline" size="sm" @click="confirmResend">
            <Mail class="size-3.5" />
            Resend invitation
          </Button>
          <DropdownMenu v-if="hasDropdown">
            <DropdownMenuTrigger as-child>
              <Button variant="outline" size="icon-sm" aria-label="More actions" data-test="more-actions">
                <Ellipsis class="size-4" />
              </Button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end" class="min-w-[220px]">
              <DropdownMenuItem v-if="canChangeRole" data-test="change-role" @select="openDialog('changeRole')">
                Change role
              </DropdownMenuItem>
              <DropdownMenuItem v-if="canLockUnlock && isLocked" data-test="unlock-account" @select="openDialog('unlock')">
                Unlock account
              </DropdownMenuItem>
              <DropdownMenuItem v-if="canLockUnlock && !isLocked" data-test="lock-account" @select="openDialog('lock')">
                Lock account
              </DropdownMenuItem>
              <DropdownMenuSeparator v-if="hasDestructive && (canChangeRole || canLockUnlock)" />
              <DropdownMenuItem v-if="canResendCancel" variant="destructive" data-test="cancel-invitation" @select="confirmCancelInvite">
                Cancel invitation
              </DropdownMenuItem>
              <DropdownMenuItem v-if="canDelete" variant="destructive" data-test="delete-item" @select="openDialog('delete')">
                Delete admin
              </DropdownMenuItem>
            </DropdownMenuContent>
          </DropdownMenu>
        </div>
      </div>

      <!-- profile card -->
      <Card class="mb-3.5">
        <CardHeader class="border-b border-line-soft px-5 py-4">
          <CardTitle class="text-[13.5px]">Profile</CardTitle>
        </CardHeader>

        <!-- view mode -->
        <div v-if="!editing" class="grid grid-cols-2 gap-x-7 gap-y-4 p-5">
          <div>
            <div class="mb-1 text-xs font-medium text-muted-foreground">First name</div>
            <div class="text-sm">{{ user.firstName || '—' }}</div>
          </div>
          <div>
            <div class="mb-1 text-xs font-medium text-muted-foreground">Last name</div>
            <div class="text-sm">{{ user.lastName || '—' }}</div>
          </div>
          <div class="col-span-2">
            <div class="mb-1 text-xs font-medium text-muted-foreground">Email</div>
            <div class="text-sm">{{ user.email }}</div>
          </div>
          <div>
            <div class="mb-1 text-xs font-medium text-muted-foreground">Phone</div>
            <div class="text-sm" :class="{ 'text-muted-foreground': !user.phoneNumber }">{{ user.phoneNumber || '—' }}</div>
          </div>
          <div>
            <div class="mb-1 text-xs font-medium text-muted-foreground">Title</div>
            <div class="text-sm" :class="{ 'text-muted-foreground': !user.title }">{{ user.title || '—' }}</div>
          </div>
          <div class="col-span-2">
            <div class="mb-1 text-xs font-medium text-muted-foreground">Time zone</div>
            <div class="text-sm" :class="{ 'text-muted-foreground': !user.timeZone }">{{ user.timeZone || '—' }}</div>
          </div>
          <div>
            <div class="mb-1 text-xs font-medium text-muted-foreground">Colour</div>
            <div class="flex items-center gap-1.5 text-sm">
              <span
                v-if="user.color"
                class="inline-block size-3.5 rounded-full border border-black/10"
                :style="{ background: user.color }"
              />
              {{ AVATAR_COLORS.find(c => c.hex.toLowerCase() === (user!.color || '').toLowerCase())?.label || user.color || '—' }}
            </div>
          </div>
        </div>

        <!-- edit mode -->
        <form v-else v-scroll-to-error class="p-5" novalidate @submit.prevent="saveProfile">
          <div class="grid grid-cols-2 gap-x-6 gap-y-4">
            <FormField id="user-firstName" label="First name" :error="nameError">
              <template #default="field">
                <Input v-model="form.firstName" v-bind="field" data-test="firstName" @input="serverErrors.firstName = ''" />
              </template>
            </FormField>
            <FormField id="user-lastName" label="Last name" optional>
              <template #default="field">
                <Input v-model="form.lastName" v-bind="field" data-test="lastName" />
              </template>
            </FormField>
            <FormField id="user-email" label="Email" :error="emailError" class="col-span-2">
              <template #default="field">
                <Input v-model="form.email" v-bind="field" type="email" data-test="email" @input="serverErrors.email = ''" />
              </template>
            </FormField>
            <FormField id="user-phone" label="Phone" optional>
              <template #default="field">
                <Input v-model="form.phoneNumber" v-bind="field" type="tel" />
              </template>
            </FormField>
            <FormField id="user-title" label="Title" optional>
              <template #default="field">
                <Input v-model="form.title" v-bind="field" />
              </template>
            </FormField>
            <FormField id="user-timezone" label="Time zone" optional class="col-span-2">
              <template #default="field">
                <Input v-model="form.timeZone" v-bind="field" placeholder="e.g. Europe/London" />
              </template>
            </FormField>
            <div class="col-span-2">
              <div class="mb-1.5 text-sm font-medium">Colour</div>
              <div class="flex gap-2">
                <button
                  v-for="c in AVATAR_COLORS"
                  :key="c.hex"
                  type="button"
                  class="size-7 rounded-full border-2 transition-transform hover:scale-110 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                  :style="{ background: c.hex, borderColor: (form.color || '').toLowerCase() === c.hex.toLowerCase() ? '#000' : 'transparent' }"
                  :aria-label="c.label"
                  :aria-pressed="form.color?.toLowerCase() === c.hex.toLowerCase()"
                  @click="form.color = c.hex"
                />
              </div>
            </div>
          </div>
          <AppAlert v-if="serverErrors.other" variant="danger" :title="serverErrors.other" class="mt-4" />
        </form>

        <CardFooter v-if="editing" class="justify-end gap-2 border-t border-line-soft px-5 py-3">
          <Button type="button" variant="outline" :disabled="saving" @click="discardEdit">Discard</Button>
          <Button type="submit" :disabled="saving" @click="saveProfile" data-test="save-profile">
            <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
            Save changes
          </Button>
        </CardFooter>
      </Card>

      <!-- role card -->
      <Card class="mb-3.5">
        <CardHeader class="border-b border-line-soft px-5 py-4">
          <CardTitle class="text-[13.5px]">Role</CardTitle>
        </CardHeader>
        <div v-if="user.roleName" class="flex items-center gap-3 p-5">
          <div class="flex size-9 shrink-0 items-center justify-center rounded-lg border border-line-soft bg-muted text-sm font-bold">
            {{ user.roleName.charAt(0).toUpperCase() }}
          </div>
          <div>
            <div class="text-sm font-medium">{{ user.roleName }}</div>
            <RouterLink
              v-if="user.roleId && auth.can(Permissions.RolesRead)"
              :to="{ name: 'role', params: { id: user.roleId } }"
              class="mt-0.5 block text-xs text-muted-foreground hover:text-foreground"
            >
              View role and permissions →
            </RouterLink>
          </div>
        </div>
        <div v-else class="p-5 text-sm text-muted-foreground">No role assigned.</div>
        <CardFooter v-if="isMe" class="border-t border-line-soft px-5 py-3 text-sm text-muted-foreground">
          To change your role, ask another admin.
        </CardFooter>
      </Card>

      <!-- invitation card (Invited only) -->
      <Card v-if="isInvited" class="mb-3.5">
        <CardHeader class="border-b border-line-soft px-5 py-4">
          <CardTitle class="text-[13.5px]">Invitation</CardTitle>
          <CardDescription>
            {{ user.firstName }} hasn't accepted yet.
            <span v-if="inviteDaysLeft"> The link {{ inviteDaysLeft }}.</span>
          </CardDescription>
        </CardHeader>
        <div class="divide-y divide-line-soft px-5">
          <div v-if="user.inviteExpiresAt" class="flex items-baseline justify-between gap-4 py-2.5">
            <span class="text-[13px] text-muted-foreground">Expires</span>
            <span class="text-[13.5px]">{{ formatDateTime(user.inviteExpiresAt) }}</span>
          </div>
        </div>
        <CardFooter v-if="canResendCancel" class="justify-between gap-3 border-t border-line-soft px-5 py-3">
          <span class="text-[13px] text-muted-foreground">Cancel to remove this admin and free the email address.</span>
          <Button
            variant="outline"
            size="sm"
            class="border-destructive/40 text-destructive hover:bg-destructive/5"
            @click="confirmCancelInvite"
          >
            Cancel invitation
          </Button>
        </CardFooter>
      </Card>

      <!-- security card -->
      <Card>
        <CardHeader class="border-b border-line-soft px-5 py-4">
          <CardTitle class="text-[13.5px]">Security</CardTitle>
        </CardHeader>
        <div class="divide-y divide-line-soft px-5">
          <div class="flex items-baseline justify-between gap-4 py-2.5">
            <span class="text-[13px] text-muted-foreground">Last sign-in</span>
            <span class="text-[13.5px]" data-test="last-login">
              {{ user.lastLogin ? formatRecent(user.lastLogin) : 'Never' }}
            </span>
          </div>
          <template v-if="isLocked">
            <div class="flex items-baseline justify-between gap-4 py-2.5">
              <span class="text-[13px] text-muted-foreground">Locked</span>
              <span class="text-[13.5px]">{{ formatDateTime(user.lockedAt) }}</span>
            </div>
            <div class="flex items-baseline justify-between gap-4 py-2.5">
              <span class="text-[13px] text-muted-foreground">Reason</span>
              <span class="text-[13.5px] text-destructive">
                {{ user.lockReason === 'TooManyAttempts' ? 'Too many failed sign-ins' : 'Locked by an admin' }}
              </span>
            </div>
          </template>
        </div>
      </Card>

    </template>

    <!-- dialogs -->
    <ConfirmDialog
      :open="showLock"
      :title="`Lock ${user?.fullName}?`"
      description="They won't be able to sign in until an admin unlocks the account."
      confirm-text="Lock account"
      :loading="actionLoading"
      :error="actionError"
      danger
      @confirm="confirmLock"
      @cancel="closeAll"
    />

    <ConfirmDialog
      :open="showUnlock"
      :title="`Unlock ${user?.fullName}?`"
      description="They'll be able to sign in again straight away."
      confirm-text="Unlock account"
      :loading="actionLoading"
      :error="actionError"
      @confirm="confirmUnlock"
      @cancel="closeAll"
    />

    <ConfirmDialog
      :open="showDelete"
      :title="`Delete ${user?.fullName}?`"
      description="This removes their access for good. The email address is freed so it can be used again."
      confirm-text="Delete admin"
      :loading="actionLoading"
      :error="actionError"
      danger
      data-test="delete-dialog"
      @confirm="confirmDelete"
      @cancel="closeAll"
    />

    <ChangeRoleDialog
      v-if="user"
      :open="showChangeRole"
      :user-id="user.id"
      :current-role-id="user.roleId"
      :user-name="user.fullName || user.email"
      @changed="onRoleChanged"
      @cancel="closeAll"
    />
</template>
