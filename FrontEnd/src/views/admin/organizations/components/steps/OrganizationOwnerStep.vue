<script setup lang="ts">
import type { EmailCheckStatus } from '@/components/form/EmailInput.vue'
import type { OwnerEmailCheck } from '@/services/organizations'
import type { FormErrors, OrganizationForm } from '../../organizationForm'
import { computed, watch } from 'vue'
import UserAvatar from '@/components/display/UserAvatar.vue'
import EmailInput from '@/components/form/EmailInput.vue'
import FormField from '@/components/form/FormField.vue'
import FormSection from '@/components/page/FormSection.vue'
import { Input } from '@/components/ui/input'
import { checkOwnerEmail } from '@/services/organizations'

const props = defineProps<{ errors: FormErrors }>()
const form = defineModel<OrganizationForm>('form', { required: true })
const ownerCheck = defineModel<OwnerEmailCheck | null>('ownerCheck', { default: null })
const emailStatus = defineModel<EmailCheckStatus>('emailStatus', { default: 'idle' })

watch(() => form.value.owner.email, () => {
  ownerCheck.value = null
})

async function check(email: string) {
  const result = await checkOwnerEmail(email)
  if (email === form.value.owner.email.trim()) ownerCheck.value = result
  return result.status === 'Admin'
}

const existing = computed(() => ownerCheck.value?.status === 'OrganizationUser' ? ownerCheck.value : null)
const existingName = computed(() => existing.value ? `${existing.value.firstName ?? ''} ${existing.value.lastName ?? ''}`.trim() : '')
const emailError = computed(() => emailStatus.value === 'taken'
  ? 'This email belongs to an admin of this portal. Use another email for the owner.'
  : props.errors['owner-email'])
const emailHint = computed(() => emailStatus.value === 'available' && !existing.value
  ? 'New to us: they become a user of this organization.'
  : 'Their first user. We email them the welcome message and the first invoice.')
</script>

<template>
  <div class="flex flex-col gap-6">
    <FormSection title="Owner" description="The organization's first user and owner. One person can own several organizations.">
      <FormField id="owner-email" label="Email" :error="emailError" :hint="emailHint" v-slot="field">
        <EmailInput v-bind="field" v-model="form.owner.email" v-model:status="emailStatus" :check="check" maxlength="256" data-test="owner-email" />
      </FormField>

      <div v-if="existing" class="flex items-center gap-3 rounded-xl border px-4 py-3" role="status" data-test="owner-existing">
        <UserAvatar :first-name="existing.firstName ?? undefined" :last-name="existing.lastName ?? undefined" :email="form.owner.email" />
        <span class="flex min-w-0 flex-col gap-0.5">
          <span class="text-sm font-medium">{{ existingName }} already has an account</span>
          <span class="text-[13px] text-muted-foreground">
            {{ existing.ownedOrganizations
              ? `They own ${existing.ownedOrganizations} ${existing.ownedOrganizations === 1 ? 'organization' : 'organizations'}. They'll own this one too.`
              : 'They become the owner of this organization too.' }}
          </span>
        </span>
      </div>

      <div v-else class="grid gap-5 lg:grid-cols-2">
        <FormField id="owner-first-name" label="First name" :error="errors['owner-first-name']" v-slot="field">
          <Input v-bind="field" v-model="form.owner.firstName" maxlength="100" autocomplete="given-name" data-test="owner-first-name" />
        </FormField>
        <FormField id="owner-last-name" label="Last name" :error="errors['owner-last-name']" v-slot="field">
          <Input v-bind="field" v-model="form.owner.lastName" maxlength="100" autocomplete="family-name" data-test="owner-last-name" />
        </FormField>
      </div>
    </FormSection>
  </div>
</template>
