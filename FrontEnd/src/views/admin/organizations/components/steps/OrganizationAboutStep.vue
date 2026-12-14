<script setup lang="ts">
import type { FormErrors, OrganizationForm } from '../../organizationForm'
import PillGroup from '@/components/form/PillGroup.vue'
import FormSection from '@/components/page/FormSection.vue'
import { companySizeOptions, industryOptions, referralOptions } from '../../organizationOptions'

defineProps<{ errors: FormErrors }>()
const form = defineModel<OrganizationForm>('form', { required: true })
</script>

<template>
  <div class="flex flex-col gap-6">
    <FormSection title="Company" description="Helps us understand who our customers are. Only admins see it.">
      <PillGroup id="org-size" v-model="form.companySize" label="Company size" :options="companySizeOptions" :error="errors['org-size']" />
      <PillGroup id="org-industry" v-model="form.industry" label="Industry" :options="industryOptions" :error="errors['org-industry']" />
    </FormSection>
    <FormSection title="How they found us" description="Optional. Select the chosen pill again to clear it.">
      <PillGroup id="org-referral" v-model="form.referralSource" label="Where they heard about us" :options="referralOptions" optional clearable :error="errors['org-referral']" />
    </FormSection>
  </div>
</template>
