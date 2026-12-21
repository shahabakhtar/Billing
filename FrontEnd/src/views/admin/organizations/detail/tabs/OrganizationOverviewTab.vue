<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import StatusDot from '@/components/display/StatusDot.vue'
import { Card } from '@/components/ui/card'
import { formatDate } from '@/lib/date'
import { formatDay, companySizeOptions, industryOptions, labelOf, referralOptions, subscriptionStatus } from '../../organizationOptions'
import { useOrganizationDetail } from '../organizationDetail'

const { organization } = useOrganizationDetail()

const subscription = computed(() => organization.value?.subscription ?? null)
const status = computed(() => subscription.value ? subscriptionStatus(subscription.value.status) : null)

const details = computed(() => {
  const value = organization.value
  if (!value) return []
  return [
    { label: 'Legal name', value: value.legalName },
    { label: 'Registration number', value: value.registrationNumber },
    { label: 'Email', value: value.email },
    { label: 'Phone', value: value.phoneNumber },
    { label: 'Website', value: value.website },
    { label: 'Country', value: value.countryName },
    { label: 'Address', value: value.address ?? '' },
  ]
})

const about = computed(() => {
  const value = organization.value
  if (!value) return []
  return [
    { label: 'Company size', value: labelOf(companySizeOptions, value.companySize) },
    { label: 'Industry', value: labelOf(industryOptions, value.industry) },
    { label: 'Heard about us', value: labelOf(referralOptions, value.referralSource) },
  ]
})

const settings = computed(() => {
  const value = organization.value
  if (!value) return []
  return [
    { label: 'Currency', value: value.currency ?? '' },
    { label: 'Time zone', value: value.timeZone },
    { label: 'Date format', value: value.dateFormat },
    { label: 'Trial used', value: value.trialUsedAt ? formatDate(value.trialUsedAt) : 'Not yet' },
  ]
})
</script>

<template>
  <div v-if="organization" class="grid gap-4 lg:grid-cols-[1fr_340px]">
    <div class="flex flex-col gap-4">
      <Card class="gap-4 p-5">
        <h2 class="m-0 text-sm font-semibold">Details</h2>
        <dl class="m-0 grid gap-x-6 gap-y-3 sm:grid-cols-2">
          <div v-for="item in details" :key="item.label" class="flex min-w-0 flex-col">
            <dt class="text-xs text-muted-foreground">{{ item.label }}</dt>
            <dd class="m-0 text-sm break-words">{{ item.value || '—' }}</dd>
          </div>
        </dl>
      </Card>
      <Card class="gap-4 p-5">
        <h2 class="m-0 text-sm font-semibold">About</h2>
        <dl class="m-0 flex flex-col gap-3">
          <div v-for="item in about" :key="item.label" class="flex flex-wrap items-center gap-3">
            <dt class="w-32 text-xs text-muted-foreground">{{ item.label }}</dt>
            <dd class="m-0">
              <span v-if="item.value" class="inline-flex h-7 items-center rounded-full bg-foreground px-3 text-xs font-medium text-background">{{ item.value }}</span>
              <span v-else class="text-sm text-muted-foreground">Not given</span>
            </dd>
          </div>
        </dl>
      </Card>
    </div>
    <div class="flex flex-col gap-4">
      <Card class="gap-3 p-5">
        <div class="flex items-center justify-between gap-2">
          <h2 class="m-0 text-sm font-semibold">Subscription</h2>
          <RouterLink v-if="subscription" :to="{ name: 'organization-subscription', params: { id: organization.id } }" class="text-[13px] text-muted-foreground hover:text-foreground hover:underline">View</RouterLink>
        </div>
        <template v-if="subscription">
          <span class="flex flex-wrap items-center gap-2 text-sm"><StatusDot :tone="status!.tone" />{{ status!.label }} on {{ subscription.planName }}</span>
          <span class="text-[13px] text-muted-foreground">{{ subscription.regionName }} region · {{ subscription.gatewayName }}</span>
          <span v-if="subscription.trialEndsAt" class="text-[13px] text-muted-foreground">Trial until {{ formatDay(subscription.trialEndsAt) }}</span>
        </template>
        <p v-else class="m-0 text-sm text-muted-foreground">No subscription.</p>
      </Card>
      <Card class="gap-3 p-5">
        <h2 class="m-0 text-sm font-semibold">Settings</h2>
        <dl class="m-0 grid grid-cols-[auto_1fr] gap-x-4 gap-y-1.5 text-[13px]">
          <template v-for="item in settings" :key="item.label">
            <dt class="text-muted-foreground">{{ item.label }}</dt>
            <dd class="m-0">{{ item.value || '—' }}</dd>
          </template>
        </dl>
      </Card>
    </div>
  </div>
</template>
