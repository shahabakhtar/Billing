<script setup lang="ts">
import type { AvailabilityStatus } from '@/components/form/AvailabilityInput.vue'
import type { FormErrors, PlanForm } from '../../planForm'
import { computed } from 'vue'
import AvailabilityInput from '@/components/form/AvailabilityInput.vue'
import FormField from '@/components/form/FormField.vue'
import RadioCard from '@/components/form/RadioCard.vue'
import RadioCardGroup from '@/components/form/RadioCardGroup.vue'
import Textarea from '@/components/form/Textarea.vue'
import { planCodeTaken, planNameTaken } from '@/services/plans'
import FormSection from '../FormSection.vue'

const props = defineProps<{ errors: FormErrors, planId?: string, codeLocked: boolean, readonly: boolean }>()
const form = defineModel<PlanForm>('form', { required: true })
const nameStatus = defineModel<AvailabilityStatus>('nameStatus', { default: 'idle' })
const codeStatus = defineModel<AvailabilityStatus>('codeStatus', { default: 'idle' })

const nameError = computed(() => nameStatus.value === 'taken'
  ? `A plan called ${form.value.name.trim()} already exists.`
  : props.errors['plan-name'])
const codeError = computed(() => codeStatus.value === 'taken'
  ? `The code ${form.value.code.trim().toUpperCase()} is used by another plan.`
  : props.errors['plan-code'])
</script>

<template>
  <div class="flex flex-col gap-6">
    <FormSection title="Plan details" description="How the plan is named. Customers see the name and description when they choose a plan and on their invoices.">
      <div class="grid gap-5 lg:grid-cols-2">
        <FormField id="plan-name" label="Plan name" :error="nameError" v-slot="field">
          <AvailabilityInput
            v-model="form.name"
            v-model:status="nameStatus"
            v-bind="field"
            :check="value => planNameTaken(value, planId).then(result => result.taken)"
            :disabled="readonly"
            maxlength="100"
            placeholder="For example, Business"
            autocomplete="off"
            data-test="plan-name"
          />
        </FormField>

        <FormField
          id="plan-code"
          label="Code"
          :error="codeError"
          :hint="codeLocked ? 'Fixed because organizations subscribe to it.' : 'Letters, numbers and dashes. It can\'t change once an organization subscribes.'"
          v-slot="field"
        >
          <AvailabilityInput
            v-model="form.code"
            v-model:status="codeStatus"
            v-bind="field"
            :check="value => planCodeTaken(value, planId).then(result => result.taken)"
            :disabled="readonly || codeLocked"
            maxlength="40"
            placeholder="Made from the name if you leave it empty"
            autocomplete="off"
            data-test="plan-code"
          />
        </FormField>
      </div>

      <FormField id="plan-description" label="Description" optional :error="errors['plan-description']" :hint="`${form.description.length} of 1000 characters.`" v-slot="field">
        <Textarea
          v-bind="field"
          v-model="form.description"
          rows="3"
          maxlength="1000"
          :disabled="readonly"
          data-test="plan-description"
        />
      </FormField>
    </FormSection>

    <FormSection title="Who can choose it" description="Public plans are offered to customers. Private plans are only assigned by an admin.">
      <RadioCardGroup id="plan-audience" label="Who can choose it" hide-label :disabled="readonly">
        <RadioCard v-model="form.isPublic" :value="true" name="plan-audience" title="Customers and admins" data-test="audience-customers">
          Shown at sign-up and when an organization changes plan.
        </RadioCard>
        <RadioCard v-model="form.isPublic" :value="false" name="plan-audience" title="Admins only" data-test="audience-admins">
          Hidden from customers. An admin assigns it, for example a negotiated deal.
        </RadioCard>
      </RadioCardGroup>
    </FormSection>
  </div>
</template>
