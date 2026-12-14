<script setup lang="ts">
import type { CountryOption } from '@/services/regions'
import type { FormErrors, OrganizationForm } from '../../organizationForm'
import { computed } from 'vue'
import CountryPicker from '@/components/form/CountryPicker.vue'
import FormField from '@/components/form/FormField.vue'
import FormSection from '@/components/page/FormSection.vue'
import { Input } from '@/components/ui/input'

const props = defineProps<{ errors: FormErrors, countries: CountryOption[], countriesError?: string | null }>()
const form = defineModel<OrganizationForm>('form', { required: true })
  
// Countries in a region are suggested first: they are the ones plans are priced for.
const suggested = computed(() => props.countries.filter(country => country.regionId))
</script>

<template>
  <div class="flex flex-col gap-6">
    <FormSection title="Organization" description="The customer's name as it appears in the portal, on invoices and in emails.">
      <FormField id="org-name" label="Name" :error="errors['org-name']" v-slot="field">
        <Input v-bind="field" v-model="form.name" maxlength="200" placeholder="For example, Indus Logistics" autocomplete="organization" data-test="org-name" />
      </FormField>
      <div class="grid gap-5 lg:grid-cols-2">
        <FormField id="org-legal-name" label="Legal name" optional :error="errors['org-legal-name']" hint="Printed on invoices when it differs from the name." v-slot="field">
          <Input v-bind="field" v-model="form.legalName" maxlength="200" data-test="org-legal-name" />
        </FormField>
        <FormField id="org-registration" label="Registration number" optional :error="errors['org-registration']" v-slot="field">
          <Input v-bind="field" v-model="form.registrationNumber" maxlength="100" data-test="org-registration" />
        </FormField>
      </div>
    </FormSection>

    <FormSection title="Country" description="Decides the region, so the plans on offer, their prices and the currency.">
      <CountryPicker
        id="org-country"
        v-model="form.countryCode"
        label="Country"
        :countries="countries"
        :suggested="suggested"
        suggested-label="Countries with their own region"
        :detail="country => country.regionName ? `${country.regionName} region` : 'Not in a region: the default region applies'"
        :error="errors['org-country']"
        :load-error="countriesError"
      />
    </FormSection>

    <FormSection title="Contact" description="How we reach the organization. Invoices go to the owner's email.">
      <div class="grid gap-5 lg:grid-cols-2">
        <FormField id="org-email" label="Email" optional :error="errors['org-email']" v-slot="field">
          <Input v-bind="field" v-model="form.email" type="email" maxlength="256" placeholder="accounts@company.com" data-test="org-email" />
        </FormField>
        <FormField id="org-phone" label="Phone" optional :error="errors['org-phone']" v-slot="field">
          <Input v-bind="field" v-model="form.phoneNumber" type="tel" maxlength="40" data-test="org-phone" />
        </FormField>
      </div>
      <FormField id="org-website" label="Website" optional :error="errors['org-website']" v-slot="field">
        <Input v-bind="field" v-model="form.website" maxlength="500" placeholder="https://company.com" data-test="org-website" />
      </FormField>
    </FormSection>

    <FormSection title="Address" description="Optional. Printed on invoices as the customer's address. Fill in the street and city, or leave it all empty.">
      <FormField id="org-address-line1" label="Street address" optional :error="errors['org-address-line1']" v-slot="field">
        <Input v-bind="field" v-model="form.address.line1" maxlength="500" autocomplete="address-line1" data-test="org-address-line1" />
      </FormField>
      <FormField id="org-address-line2" label="Building, floor or suite" optional :error="errors['org-address-line2']" v-slot="field">
        <Input v-bind="field" v-model="form.address.line2" maxlength="500" autocomplete="address-line2" />
      </FormField>
      <div class="grid gap-5 lg:grid-cols-3">
        <FormField id="org-address-city" label="City" optional :error="errors['org-address-city']" v-slot="field">
          <Input v-bind="field" v-model="form.address.city" maxlength="100" autocomplete="address-level2" data-test="org-address-city" />
        </FormField>
        <FormField id="org-address-state" label="State or province" optional :error="errors['org-address-state']" v-slot="field">
          <Input v-bind="field" v-model="form.address.state" maxlength="100" autocomplete="address-level1" />
        </FormField>
        <FormField id="org-address-postal" label="Postal code" optional :error="errors['org-address-postal']" v-slot="field">
          <Input v-bind="field" v-model="form.address.postalCode" maxlength="40" autocomplete="postal-code" />
        </FormField>
      </div>
    </FormSection>
  </div>
</template>
