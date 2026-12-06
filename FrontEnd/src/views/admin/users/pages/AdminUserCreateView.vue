<script setup lang="ts">
import type { CreateAdminUserRequest } from '@/services/adminUsers'
import type { RoleOption } from '@/services/roles'
import { ChevronLeft, LoaderCircle, Send } from '@lucide/vue'
import { computed, onMounted, reactive, ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import AppAlert from '@/components/feedback/AppAlert.vue'
import FormField from '@/components/form/FormField.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Button } from '@/components/ui/button'
import { Card, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { createAdminUser } from '@/services/adminUsers'
import { lookupRoles } from '@/services/roles'
import EmailAvailabilityInput, { type EmailCheckStatus } from '../components/EmailAvailabilityInput.vue'
import RoleSelect from '../components/RoleSelect.vue'

const router = useRouter()

// ── roles ──
const roles = ref<RoleOption[]>([])
const rolesLoading = ref(true)
const rolesError = ref<string | null>(null)

onMounted(async () => {
  try {
    roles.value = await lookupRoles()
  }
  catch {
    rolesError.value = 'Could not load roles. Refresh to try again.'
  }
  finally {
    rolesLoading.value = false
  }
})

// ── form ──
const form = reactive({
  firstName: '',
  lastName: '',
  email: '',
  roleId: '',
  title: '',
  phoneNumber: '',
  timeZone: '',
  note: '',
})

const saving = ref(false)
const submitted = ref(false)
const emailStatus = ref<EmailCheckStatus>('idle')
const serverErrors = reactive({ firstName: '', email: '', roleId: '', other: '' })

const nameError = computed(() => {
  if (!submitted.value) return serverErrors.firstName
  if (!form.firstName.trim()) return 'Enter a first name.'
  return serverErrors.firstName
})

const emailError = computed(() => {
  if (emailStatus.value === 'taken') return 'An admin with this email already exists. Use a different email.'
  if (!submitted.value) return serverErrors.email
  if (!form.email.trim()) return 'Enter a work email.'
  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email)) return 'Enter an email like name@company.com.'
  return serverErrors.email
})

const roleError = computed(() => {
  if (!submitted.value) return serverErrors.roleId
  if (!form.roleId) return 'Choose a role.'
  return serverErrors.roleId
})

const errorCount = computed(() => [nameError.value, emailError.value, roleError.value].filter(Boolean).length)
const hasErrors = computed(() => errorCount.value > 0)
const errorTitle = computed(() => errorCount.value === 1 ? '1 field needs attention' : `${errorCount.value} fields need attention`)

// ── email preview ──
const selectedRoleName = computed(() => roles.value.find(r => r.id === form.roleId)?.name ?? '')
const previewTo = computed(() => form.email.trim() || 'their work email')
const previewGreet = computed(() => form.firstName.trim() || 'there')

async function submit() {
  submitted.value = true
  serverErrors.firstName = ''
  serverErrors.email = ''
  serverErrors.roleId = ''
  serverErrors.other = ''

  if (emailStatus.value === 'checking' || hasErrors.value) return

  saving.value = true
  try {
    const req: CreateAdminUserRequest = {
      firstName: form.firstName.trim(),
      lastName: form.lastName.trim() || undefined,
      email: form.email.trim(),
      roleId: form.roleId,
      title: form.title.trim() || undefined,
      phoneNumber: form.phoneNumber.trim() || undefined,
      timeZone: form.timeZone.trim() || undefined,
      note: form.note.trim() || undefined,
    }
    const created = await createAdminUser(req)
    toast.success(`Invitation sent to ${created.email}`)
    router.push({ name: 'admin-user', params: { id: created.id } })
  }
  catch (failure) {
    if (failure instanceof ApiError) {
      for (const e of failure.errors ?? []) {
        const key = String(e.key ?? '').toLowerCase()
        const msg = e.message ?? failure.message
        if (key === 'firstname' || key === 'name') serverErrors.firstName = msg
        else if (key === 'email') serverErrors.email = msg
        else if (key === 'roleid' || key === 'role') serverErrors.roleId = msg
        else serverErrors.other = msg
      }
      if (!failure.errors?.length) serverErrors.other = failure.message
    }
    else {
      serverErrors.other = 'Something went wrong. Please try again.'
    }
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <!-- Back link -->
  <RouterLink
    :to="{ name: 'admin-users' }"
    class="mb-1 -mt-1 inline-flex items-center gap-1.5 text-[13px] text-muted-foreground hover:text-foreground"
  >
    <ChevronLeft class="size-3.5" aria-hidden="true" />
    Back to admin users
  </RouterLink>

  <PageHeader
    title="Create admin"
    description="We email them a link to set their own password. They show as Invited until they accept."
  />

  <!-- Error banner -->
  <div
    v-if="submitted && hasErrors"
    role="alert"
    class="flex items-start gap-3 rounded-xl border border-danger/30 bg-danger/5 px-4 py-3.5"
  >
    <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" class="mt-0.5 shrink-0 text-danger" aria-hidden="true">
      <circle cx="12" cy="12" r="9" /><path d="M12 7v5M12 16.5v.5" />
    </svg>
    <div class="flex flex-col gap-0.5">
      <span class="text-sm font-medium">{{ errorTitle }}</span>
      <span class="text-[13px] text-muted-foreground">Fix the highlighted fields, then create the admin again.</span>
    </div>
  </div>

  <AppAlert v-if="serverErrors.other" variant="danger" :message="serverErrors.other" />

  <form novalidate @submit.prevent="submit">
    <div class="grid grid-cols-1 gap-4 lg:grid-cols-[1fr_300px] lg:items-start">

      <!-- ── Left column: 3 cards ── -->
      <div class="flex flex-col gap-4">

        <!-- Personal details -->
        <Card>
          <CardHeader>
            <CardTitle>Personal details</CardTitle>
            <CardDescription>Shown to other admins and in activity history.</CardDescription>
          </CardHeader>
          <div class="space-y-4 px-6 pb-6">
            <div class="grid grid-cols-2 gap-4">
              <FormField id="create-firstName" label="First name" :error="nameError" v-slot="field">
                <Input v-bind="field" v-model="form.firstName" data-test="firstName" autocomplete="given-name" />
              </FormField>
              <FormField id="create-lastName" label="Last name" optional v-slot="field">
                <Input v-bind="field" v-model="form.lastName" data-test="lastName" autocomplete="family-name" />
              </FormField>
            </div>

            <FormField id="create-email" label="Work email" :error="emailError" v-slot="field">
              <EmailAvailabilityInput v-bind="field" v-model="form.email" v-model:status="emailStatus" data-test="email" />
            </FormField>

            <div class="grid grid-cols-2 gap-4">
              <FormField id="create-title" label="Job title" optional v-slot="field">
                <Input v-bind="field" v-model="form.title" data-test="title" placeholder="For example, Finance lead" autocomplete="organization-title" />
              </FormField>
              <FormField id="create-phone" label="Phone" optional v-slot="field">
                <Input v-bind="field" v-model="form.phoneNumber" type="tel" data-test="phoneNumber" placeholder="+92 300 555 0100" autocomplete="tel" />
              </FormField>
            </div>

            <FormField id="create-tz" label="Time zone" optional hint="Used for dates in their emails and reports." v-slot="field">
              <Input v-bind="field" v-model="form.timeZone" data-test="timeZone" placeholder="e.g. Asia/Karachi" />
            </FormField>
          </div>
        </Card>

        <!-- Role -->
        <Card>
          <CardHeader>
            <CardTitle>Role</CardTitle>
            <CardDescription>Decides what they can see and change. You can change it later.</CardDescription>
          </CardHeader>
          <div class="px-6 pb-6">
            <div v-if="rolesLoading" class="text-sm text-muted-foreground">
              Loading roles…
            </div>
            <AppAlert v-else-if="rolesError" variant="danger" :message="rolesError" />
            <template v-else>
              <FormField id="create-role" :error="roleError" label="" v-slot="field">
                <RoleSelect v-bind="field" v-model="form.roleId" :roles="roles" data-test="role" />
              </FormField>
              <p class="mt-2 text-[13px] text-muted-foreground">
                Takes effect when they accept the invitation.
              </p>
            </template>
          </div>
        </Card>

        <!-- Invitation -->
        <Card>
          <CardHeader>
            <CardTitle>Invitation</CardTitle>
            <CardDescription>The link works once and expires after 72 hours. You can resend it from their page.</CardDescription>
          </CardHeader>
          <div class="px-6 pb-2">
            <FormField id="create-note" label="Personal note" optional hint="Added to the invitation email." v-slot="field">
              <textarea
                :id="field.id"
                v-model="form.note"
                data-test="note"
                rows="3"
                class="border-input hover:border-c2 focus-visible:border-ring focus-visible:ring-ring/20 w-full min-w-0 rounded-lg border bg-card px-3 py-2 text-sm outline-none transition-colors focus-visible:ring-3"
                :aria-describedby="field['aria-describedby']"
              />
            </FormField>
          </div>
          <CardFooter class="flex flex-wrap items-center justify-between gap-2">
            <span class="text-[13px] text-muted-foreground">Nothing is sent until you select Create and send invitation.</span>
            <div class="flex gap-2">
              <Button variant="outline" type="button" as-child>
                <RouterLink :to="{ name: 'admin-users' }">Cancel</RouterLink>
              </Button>
              <Button type="submit" :disabled="saving || emailStatus === 'checking'" data-test="submit">
                <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
                <Send v-else aria-hidden="true" />
                Create and send invitation
              </Button>
            </div>
          </CardFooter>
        </Card>

      </div>

      <!-- ── Right column: email preview ── -->
      <Card class="sticky top-6">
        <CardHeader>
          <CardTitle>Email they'll get</CardTitle>
          <CardDescription>Updates as you type.</CardDescription>
        </CardHeader>
        <div class="px-5 pb-5">
          <!-- Headers -->
          <div class="mb-3 space-y-1.5 border-b border-line-soft pb-3 text-[13px]">
            <div class="flex gap-2">
              <span class="w-14 shrink-0 text-muted-foreground">From</span>
              <span>Billing &lt;noreply@billing.local&gt;</span>
            </div>
            <div class="flex gap-2">
              <span class="w-14 shrink-0 text-muted-foreground">To</span>
              <span class="break-all">{{ previewTo }}</span>
            </div>
            <div class="flex gap-2">
              <span class="w-14 shrink-0 text-muted-foreground">Subject</span>
              <span class="font-medium">You're invited to the Billing admin portal</span>
            </div>
          </div>

          <!-- Email body -->
          <div class="rounded-lg bg-muted/50 px-4 py-4 text-[13.5px] leading-relaxed">
            <svg width="22" height="22" viewBox="0 0 28 28" aria-hidden="true" class="mb-3">
              <rect x="5" y="3" width="18" height="22" rx="3" fill="currentColor" class="text-primary" />
              <path d="M9 10h10M9 14h10M9 18h6" stroke="white" stroke-width="1.8" stroke-linecap="round" />
            </svg>
            <p class="mb-2">Hi {{ previewGreet }},</p>
            <p class="mb-3 text-muted-foreground">
              An admin added you to the Billing admin portal<span v-if="selectedRoleName"> as <strong class="text-foreground">{{ selectedRoleName }}</strong></span>. Set a password to finish creating your account.
            </p>
            <span class="inline-flex items-center rounded-lg bg-primary px-3.5 py-1.5 text-[13px] font-medium text-primary-foreground">
              Set your password
            </span>
            <p v-if="form.note.trim()" class="mt-3 border-t border-line-soft pt-3 text-[13px] italic text-muted-foreground">
              "{{ form.note.trim() }}"
            </p>
            <p class="mt-3 text-[12px] text-muted-foreground">This link expires in 72 hours. If you weren't expecting this email, you can ignore it.</p>
          </div>
        </div>
      </Card>

    </div>
  </form>
</template>
