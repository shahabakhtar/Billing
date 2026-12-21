<script setup lang="ts">
import { ChevronDown } from '@lucide/vue'
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import LabelCapsule from '@/components/display/LabelCapsule.vue'
import StatusBadge from '@/components/display/StatusBadge.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import { Card } from '@/components/ui/card'
import { formatMoney } from '@/lib/format/money'
import { Permissions } from '@/lib/permissions'
import { useAuthStore } from '@/stores/auth'
import { formatDay, subscriptionStatus } from '../../organizationOptions'
import { useOrganizationDetail } from '../organizationDetail'

const auth = useAuthStore()
const { organization } = useOrganizationDetail()
const closedApplications = ref(new Set<string>())

const subscription = computed(() => organization.value?.subscription ?? null)
const status = computed(() => subscription.value ? subscriptionStatus(subscription.value.status) : null)
const money = (amount: number) => formatMoney(amount, subscription.value?.currency ?? organization.value?.currency ?? '')

function toggleApplication(applicationId: string) {
  if (!closedApplications.value.delete(applicationId)) closedApplications.value.add(applicationId)
}

function applicationSummary(application: { features: { isEnabled: boolean, pendingExtra: number }[] }) {
  const count = application.features.filter(feature => feature.isEnabled).length
  const waiting = application.features.reduce((sum, feature) => sum + feature.pendingExtra, 0)
  return `${count} ${count === 1 ? 'feature' : 'features'} included${waiting ? ` · +${waiting} waiting for payment` : ''}`
}

function featureText(feature: { kind: string, isEnabled: boolean, isUnlimited: boolean, quantity?: number | null }) {
  if (!feature.isEnabled) return 'Not included'
  if (feature.kind === 'Boolean') return 'Included'
  if (feature.isUnlimited) return 'Unlimited'
  return `${feature.quantity ?? 0}`
}
</script>

<template>
  <div>
    <EmptyState v-if="!subscription" title="No subscription" description="This organization isn't subscribed to a plan." />
    <div v-else class="flex flex-col gap-4">
      <Card class="gap-4 p-5">
        <div class="flex flex-wrap items-start justify-between gap-3">
          <div class="flex flex-col gap-1">
            <span class="flex flex-wrap items-center gap-2">
              <RouterLink v-if="auth.can(Permissions.PlansRead)" :to="{ name: 'plan', params: { id: subscription.planId } }" class="text-base font-semibold hover:underline">{{ subscription.planName }}</RouterLink>
              <span v-else class="text-base font-semibold">{{ subscription.planName }}</span>
              <LabelCapsule v-if="subscription.isUnrestricted">Internal</LabelCapsule>
              <StatusBadge :tone="status!.tone">{{ status!.label }}</StatusBadge>
            </span>
            <span class="text-[13px] text-muted-foreground">Version {{ subscription.versionNumber }} · {{ subscription.regionName }} region · paid by {{ subscription.gatewayName }}</span>
          </div>
          <span class="flex flex-col items-end">
            <span class="text-lg font-semibold tabular-nums">{{ subscription.amount ? money(subscription.amount) : 'Free' }}</span>
            <span class="text-xs text-muted-foreground">{{ subscription.interval === 'Monthly' ? 'a month' : 'a year' }}</span>
          </span>
        </div>
        <dl class="m-0 grid gap-x-6 gap-y-3 sm:grid-cols-2 xl:grid-cols-4">
          <div class="flex flex-col"><dt class="text-xs text-muted-foreground">Started</dt><dd class="m-0 text-sm">{{ formatDay(subscription.startedAt) }}</dd></div>
          <div class="flex flex-col"><dt class="text-xs text-muted-foreground">Trial</dt><dd class="m-0 text-sm">{{ subscription.trialEndsAt ? `Until ${formatDay(subscription.trialEndsAt)}` : 'None' }}</dd></div>
          <div class="flex flex-col"><dt class="text-xs text-muted-foreground">Current period</dt><dd class="m-0 text-sm">{{ formatDay(subscription.currentPeriodStart) }} – {{ formatDay(subscription.currentPeriodLastDay) }}</dd></div>
          <div class="flex flex-col"><dt class="text-xs text-muted-foreground">Billing</dt><dd class="m-0 text-sm">{{ subscription.interval === 'Monthly' ? 'Monthly' : 'Yearly' }}</dd></div>
        </dl>
      </Card>

      <Card v-for="application in subscription.applications" :key="application.applicationId" class="gap-0 overflow-clip p-0">
        <h2 class="m-0">
          <button
            type="button"
            class="flex w-full items-center gap-3 px-5 py-3 text-left"
            :aria-expanded="!closedApplications.has(application.applicationId)"
            :aria-controls="`application-features-${application.applicationId}`"
            :data-test="`application-toggle-${application.name}`"
            @click="toggleApplication(application.applicationId)"
          >
            <span class="flex min-w-0 flex-1 flex-wrap items-baseline gap-x-3 gap-y-0.5">
              <span class="text-sm font-semibold">{{ application.name }}</span>
              <span v-if="closedApplications.has(application.applicationId)" class="text-[13px] font-normal text-muted-foreground">{{ applicationSummary(application) }}</span>
            </span>
            <ChevronDown :class="['size-4 shrink-0 text-muted-foreground transition-transform', !closedApplications.has(application.applicationId) && 'rotate-180']" aria-hidden="true" />
          </button>
        </h2>
        <div v-show="!closedApplications.has(application.applicationId)" :id="`application-features-${application.applicationId}`" class="overflow-x-auto border-t">
          <table class="w-full border-collapse text-sm">
            <thead>
              <tr class="border-b text-left text-xs text-muted-foreground">
                <th class="px-5 py-2 font-medium">Feature</th>
                <th class="px-3 py-2 text-right font-medium">In the plan</th>
                <th class="px-3 py-2 text-right font-medium">Extras waiting for payment</th>
                <th class="px-5 py-2 text-right font-medium">Usable now</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="feature in application.features" :key="feature.applicationFeatureId" :class="['border-b last:border-b-0', !feature.isEnabled && 'text-muted-foreground']">
                <td class="px-5 py-2.5">{{ feature.name }}</td>
                <td class="px-3 py-2.5 text-right tabular-nums">{{ featureText(feature) }}</td>
                <td class="px-3 py-2.5 text-right tabular-nums">
                  <span v-if="feature.pendingExtra" :title="feature.pendingInvoiceNumber ? `On invoice ${feature.pendingInvoiceNumber}` : undefined">+{{ feature.pendingExtra }}</span>
                  <span v-else class="text-muted-foreground">—</span>
                </td>
                <td class="px-5 py-2.5 text-right font-medium tabular-nums">
                  <template v-if="!feature.isEnabled || feature.kind === 'Boolean' || feature.isUnlimited">{{ featureText(feature) }}</template>
                  <template v-else>{{ (feature.quantity ?? 0) + feature.activeExtra }}</template>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </Card>
      <p class="m-0 text-[13px] text-muted-foreground">
        The subscription keeps its own copy of the plan, so later changes to {{ subscription.planName }} don’t change what this organization gets until it renews.
      </p>
    </div>
  </div>
</template>
