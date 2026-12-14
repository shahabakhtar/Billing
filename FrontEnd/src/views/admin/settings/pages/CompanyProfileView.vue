<script setup lang="ts">
import type { CompanyProfile } from '@/services/companyProfile'
import type { CountryOption } from '@/services/regions'
import { LoaderCircle } from '@lucide/vue'
import { computed, reactive, ref } from 'vue'
import { onBeforeRouteLeave } from 'vue-router'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import AppAlert from '@/components/feedback/AppAlert.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import FormField from '@/components/form/FormField.vue'
import NativeSelect from '@/components/form/NativeSelect.vue'
import FormSection from '@/components/page/FormSection.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { formatDateTime } from '@/lib/date'
import { fieldErrors, focusFirstError, pageError as pageMessage } from '@/lib/forms'
import { Permissions } from '@/lib/permissions'
import { getCompanyProfile, saveCompanyProfile } from '@/services/companyProfile'
import { lookupAllCountries } from '@/services/regions'
import { useAuthStore } from '@/stores/auth'

/** Our company as the seller on invoices. A change applies to invoices issued from then on. */
const auth = useAuthStore()
const canEdit = computed(() => auth.can(Permissions.CompanyProfileUpdate))

const profile = ref<CompanyProfile | null>(null)
const countries = ref<CountryOption[]>([])
const loading = ref(true)
const loadError = ref<string | null>(null)
const saving = ref(false)
const pageError = ref<string | null>(null)
const submitted = ref(false)
const serverErrors = ref<Record<string, string>>({})

const emptyForm = () => ({
  name: '',
  legalName: '',
  registrationNumber: '',
  email: '',
  phoneNumber: '',
  website: '',
  line1: '',
  line2: '',
  city: '',
  state: '',
  postalCode: '',
  countryCode: '',
})
const form = reactive(emptyForm())
const saved = ref(JSON.stringify(emptyForm()))
const dirty = computed(() => JSON.stringify(form) !== saved.value)

function show(value: CompanyProfile) {
  profile.value = value
  Object.assign(form, {
    name: value.name,
    legalName: value.legalName,
    registrationNumber: value.registrationNumber,
    email: value.email,
    phoneNumber: value.phoneNumber,
    website: value.website,
    line1: value.address?.line1 ?? '',
    line2: value.address?.line2 ?? '',
    city: value.address?.city ?? '',
    state: value.address?.state ?? '',
    postalCode: value.address?.postalCode ?? '',
    countryCode: value.address?.countryCode ?? '',
  })
  saved.value = JSON.stringify(form)
}

async function load() {
  loading.value = true
  loadError.value = null
  try {
    const [value, countryPage] = await Promise.all([getCompanyProfile(), lookupAllCountries().catch(() => null)])
    countries.value = countryPage?.items ?? []
    show(value)
  }
  catch (failure) {
    loadError.value = pageMessage(failure, 'Couldn\'t load the company profile. Please try again.') ?? 'Couldn\'t load the company profile. Please try again.'
  }
  finally {
    loading.value = false
  }
}
void load()

const hasAddress = computed(() => [form.line1, form.line2, form.city, form.state, form.postalCode, form.countryCode].some(value => value.trim()))
const errors = computed(() => {
  const found: Record<string, string> = {}
  if (submitted.value) {
    if (!form.name.trim()) found.name = 'Enter the company name.'
    if (!form.email.trim()) found.email = 'Enter the billing email.'
    else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email.trim())) found.email = 'Enter an email like name@company.com.'
    if (hasAddress.value && !form.line1.trim()) found['address.line1'] = 'Enter the street address, or clear the address.'
    if (hasAddress.value && !form.city.trim()) found['address.city'] = 'Enter the city, or clear the address.'
    if (hasAddress.value && !form.countryCode) found.countryCode = 'Choose the country, or clear the address.'
  }
  return { ...serverErrors.value, ...found }
})

const shownFields = ['name', 'legalName', 'registrationNumber', 'email', 'phoneNumber', 'website', 'address.line1', 'address.line2', 'address.city', 'address.state', 'address.postalCode', 'countryCode']

async function save() {
  submitted.value = true
  serverErrors.value = {}
  pageError.value = null
  if (Object.keys(errors.value).length) {
    await focusFirstError()
    return
  }
  saving.value = true
  const text = (value: string) => value.trim() || undefined
  try {
    const result = await saveCompanyProfile({
      name: form.name.trim(),
      legalName: text(form.legalName),
      registrationNumber: text(form.registrationNumber),
      email: form.email.trim(),
      phoneNumber: text(form.phoneNumber),
      website: text(form.website),
      address: hasAddress.value
        ? { line1: text(form.line1), line2: text(form.line2), city: text(form.city), state: text(form.state), postalCode: text(form.postalCode) }
        : null,
      countryCode: hasAddress.value ? form.countryCode : undefined,
      rowVersion: profile.value?.rowVersion ?? null,
    })
    show(result)
    submitted.value = false
    toast.success('Company profile saved. New invoices use it.')
  }
  catch (failure) {
    if (failure instanceof ApiError && failure.errors.some(item => String(item.key ?? '').toLowerCase() === 'rowversion')) {
      pageError.value = 'Someone else changed the company profile. Reload the page to see their changes.'
      return
    }
    serverErrors.value = fieldErrors(failure)
    pageError.value = pageMessage(failure, 'Couldn\'t save the company profile. Please try again.', shownFields)
    await focusFirstError()
  }
  finally {
    saving.value = false
  }
}

function discard() {
  Object.assign(form, JSON.parse(saved.value))
  submitted.value = false
  serverErrors.value = {}
}

onBeforeRouteLeave(() => {
  if (!dirty.value || saving.value) return true
  return window.confirm('You have changes that aren\'t saved. Leave without saving them?')
})
</script>

<template>
  <PageHeader title="Company profile" description="Our company as the seller on invoices and in emails. Changes apply to invoices issued from now on; issued invoices keep what they were issued with." />

  <div v-if="loading" class="flex flex-col gap-4" role="status" aria-label="Loading the company profile">
    <Skeleton class="h-72 w-full rounded-xl" />
  </div>

  <AppAlert v-else-if="loadError" variant="danger" :title="loadError">
    <template #action>
      <Button variant="outline" size="sm" @click="load">Try again</Button>
    </template>
  </AppAlert>

  <template v-else-if="profile">
    <AppAlert v-if="!profile.isFilledIn" variant="attention" title="Not filled in yet" class="mb-4" data-test="not-filled-in">
      Invoices show no seller and “how to pay” says only “contact us” until these details are saved.
    </AppAlert>
    <AppAlert v-if="!canEdit" variant="info" title="You can view the company profile but not change it." class="mb-4" />
    <AppAlert v-if="pageError" variant="danger" :title="pageError" class="mb-4" />

    <Card class="gap-0 p-0">
      <form v-scroll-to-error novalidate class="flex flex-col gap-6 p-5 md:p-6" @submit.prevent="save">
        <fieldset :disabled="!canEdit || saving" class="m-0 flex min-w-0 flex-col gap-6 border-0 p-0">
          <FormSection title="Company" description="The name printed as the seller on invoices.">
            <FormField id="name" label="Company name" :error="errors.name" v-slot="field">
              <Input v-bind="field" v-model="form.name" maxlength="200" data-test="company-name" />
            </FormField>
            <div class="grid gap-5 lg:grid-cols-2">
              <FormField id="legalName" label="Legal name" optional :error="errors.legalName" v-slot="field">
                <Input v-bind="field" v-model="form.legalName" maxlength="200" />
              </FormField>
              <FormField id="registrationNumber" label="Registration number" optional :error="errors.registrationNumber" v-slot="field">
                <Input v-bind="field" v-model="form.registrationNumber" maxlength="100" />
              </FormField>
            </div>
          </FormSection>

          <FormSection title="Contact" description="The billing email is the address in “Contact us at … to pay” on invoices and in the welcome email.">
            <FormField id="email" label="Billing email" :error="errors.email" v-slot="field">
              <Input v-bind="field" v-model="form.email" type="email" maxlength="256" placeholder="billing@company.com" data-test="company-email" />
            </FormField>
            <div class="grid gap-5 lg:grid-cols-2">
              <FormField id="phoneNumber" label="Phone" optional :error="errors.phoneNumber" v-slot="field">
                <Input v-bind="field" v-model="form.phoneNumber" type="tel" maxlength="40" />
              </FormField>
              <FormField id="website" label="Website" optional :error="errors.website" v-slot="field">
                <Input v-bind="field" v-model="form.website" maxlength="500" />
              </FormField>
            </div>
          </FormSection>

          <FormSection title="Address" description="Optional. Printed under the company name on invoices. Fill in the street, city and country, or leave it all empty.">
            <FormField id="address.line1" label="Street address" optional :error="errors['address.line1']" v-slot="field">
              <Input v-bind="field" v-model="form.line1" maxlength="500" data-test="company-line1" />
            </FormField>
            <FormField id="address.line2" label="Building, floor or suite" optional :error="errors['address.line2']" v-slot="field">
              <Input v-bind="field" v-model="form.line2" maxlength="500" />
            </FormField>
            <div class="grid gap-5 lg:grid-cols-3">
              <FormField id="address.city" label="City" optional :error="errors['address.city']" v-slot="field">
                <Input v-bind="field" v-model="form.city" maxlength="100" data-test="company-city" />
              </FormField>
              <FormField id="address.state" label="State or province" optional :error="errors['address.state']" v-slot="field">
                <Input v-bind="field" v-model="form.state" maxlength="100" />
              </FormField>
              <FormField id="address.postalCode" label="Postal code" optional :error="errors['address.postalCode']" v-slot="field">
                <Input v-bind="field" v-model="form.postalCode" maxlength="40" />
              </FormField>
            </div>
            <FormField id="countryCode" label="Country" optional :error="errors.countryCode" v-slot="field">
              <NativeSelect v-bind="field" v-model="form.countryCode" data-test="company-country">
                <option value="">Choose a country</option>
                <option v-for="country in countries" :key="country.code" :value="country.code">{{ country.name }}</option>
              </NativeSelect>
            </FormField>
          </FormSection>
        </fieldset>
      </form>

      <div class="flex flex-wrap items-center gap-2.5 border-t px-5 py-4 md:px-6">
        <span class="flex-1 text-[13px] text-muted-foreground">
          <template v-if="profile.updatedAt">Last saved {{ formatDateTime(profile.updatedAt) }}<template v-if="profile.updatedByName"> by {{ profile.updatedByName }}</template>.</template>
          <template v-else>Not saved yet.</template>
        </span>
        <template v-if="canEdit">
          <Button v-if="dirty" variant="outline" :disabled="saving" @click="discard">Discard changes</Button>
          <Button :disabled="saving || !dirty" data-test="save-company" @click="save">
            <LoaderCircle v-if="saving" class="animate-spin" aria-hidden="true" />
            Save
          </Button>
        </template>
      </div>
    </Card>
  </template>
</template>
