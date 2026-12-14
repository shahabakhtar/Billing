<script setup lang="ts">
import type { OrganizationDetails, OrganizationInvoice } from '@/services/organizations'
import { ChevronLeft, Info } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import LabelCapsule from '@/components/display/LabelCapsule.vue'
import StatusBadge from '@/components/display/StatusBadge.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import UserAvatar from '@/components/display/UserAvatar.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { formatDate } from '@/lib/date'
import { pageError } from '@/lib/forms'
import { formatMoney } from '@/lib/format/money'
import { Permissions } from '@/lib/permissions'
import { getOrganization, getOrganizationInvoices } from '@/services/organizations'
import { useAuthStore } from '@/stores/auth'
import InvoiceDialog from '../components/dialogs/InvoiceDialog.vue'
import {
  companySizeOptions,
  daysUntil,
  formatDay,
  industryOptions,
  invoiceKindLabels,
  invoiceStatus,
  labelOf,
  monogram,
  referralOptions,
  subscriptionStatus,
} from '../organizationOptions'

/** One organization: its details, current subscription with its copy of the plan, invoices, users and applications. Read only. */
const props = defineProps<{ id: string }>()

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()

const organization = ref<OrganizationDetails | null>(null)
const loading = ref(true)
const loadError = ref<string | null>(null)

const invoices = ref<OrganizationInvoice[] | null>(null)
const invoicesError = ref<string | null>(null)
const openInvoice = ref<string | null>(null)

async function load() {
  loading.value = true
  loadError.value = null
  invoices.value = null
  try {
    organization.value = await getOrganization(props.id)
  }
  catch (failure) {
    loadError.value = pageError(failure, 'Couldn\'t load the organization. Please try again.') ?? 'Couldn\'t load the organization. Please try again.'
  }
  finally {
    loading.value = false
  }
}

async function loadInvoices() {
  invoicesError.value = null
  try {
    invoices.value = await getOrganizationInvoices(props.id)
  }
  catch (failure) {
    invoicesError.value = pageError(failure, 'Couldn\'t load the invoices. Please try again.') ?? 'Couldn\'t load the invoices. Please try again.'
  }
}

watch(() => props.id, load, { immediate: true })

type TabKey = 'overview' | 'subscription' | 'invoices' | 'users' | 'applications'
const tabKeys: TabKey[] = ['overview', 'subscription', 'invoices', 'users', 'applications']
const isTab = (value: unknown): value is TabKey => tabKeys.includes(value as TabKey)
const tab = ref<TabKey>(isTab(route.query.tab) ? route.query.tab : 'overview')

watch(tab, (value) => {
  if (route.query.tab !== value) void router.replace({ query: { ...route.query, tab: value === 'overview' ? undefined : value } })
  if (value === 'invoices' && !invoices.value) void loadInvoices()
}, { immediate: true })

const tabs = computed(() => {
  const value = organization.value
  return [
    { key: 'overview' as TabKey, label: 'Overview', count: null },
    { key: 'subscription' as TabKey, label: 'Subscription', count: null },
    { key: 'invoices' as TabKey, label: 'Invoices', count: value?.invoiceCount ?? null },
    { key: 'users' as TabKey, label: 'Users', count: value?.users.length ?? null },
    { key: 'applications' as TabKey, label: 'Applications', count: value?.applications.filter(item => item.inPlan).length ?? null },
  ]
})

function moveTab(event: KeyboardEvent, index: number) {
  const step = event.key === 'ArrowRight' ? 1 : event.key === 'ArrowLeft' ? -1 : 0
  if (!step) return
  event.preventDefault()
  const next = tabs.value[(index + step + tabs.value.length) % tabs.value.length]!
  tab.value = next.key
  document.getElementById(`tab-${next.key}`)?.focus()
}

const subscription = computed(() => organization.value?.subscription ?? null)
const status = computed(() => subscription.value ? subscriptionStatus(subscription.value.status) : null)
const owner = computed(() => organization.value?.users.find(user => user.isOwner) ?? null)
const trialLeft = computed(() => subscription.value?.status === 'Trialing' ? daysUntil(subscription.value.trialEndsAt) : null)
const trialDays = computed(() => {
  const value = subscription.value
  if (!value?.trialEndsAt) return 0
  return Math.max(1, Math.round((new Date(`${value.trialEndsAt.slice(0, 10)}T00:00:00`).getTime() - new Date(`${value.startedAt.slice(0, 10)}T00:00:00`).getTime()) / 86_400_000))
})
const money = (amount: number) => formatMoney(amount, subscription.value?.currency ?? organization.value?.currency ?? '')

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

function featureText(feature: { kind: string, isEnabled: boolean, isUnlimited: boolean, quantity?: number | null, unitLabel: string, name: string }) {
  if (!feature.isEnabled) return 'Not included'
  if (feature.kind === 'Boolean') return 'Included'
  if (feature.isUnlimited) return 'Unlimited'
  return `${feature.quantity ?? 0}`
}
</script>

<template>
  <div class="flex flex-col gap-5">
    <div v-if="loading" class="flex flex-col gap-5" role="status" aria-label="Loading the organization">
      <div class="flex items-center gap-4">
        <Skeleton class="size-14 rounded-2xl" />
        <div class="flex flex-col gap-2">
          <Skeleton class="h-7 w-56" />
          <Skeleton class="h-4 w-72" />
        </div>
      </div>
      <div class="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <Skeleton v-for="item in 4" :key="item" class="h-24 rounded-xl" />
      </div>
      <Skeleton class="h-64 rounded-xl" />
    </div>

    <AppAlert v-else-if="loadError" variant="danger" :title="loadError">
      <template #action>
        <Button variant="outline" size="sm" @click="load">Try again</Button>
      </template>
    </AppAlert>

    <template v-else-if="organization">
      <div>
        <RouterLink :to="{ name: 'organizations' }" class="mb-3 inline-flex items-center gap-1.5 text-[13px] text-muted-foreground hover:text-foreground">
          <ChevronLeft class="size-3.5" aria-hidden="true" />Organizations
        </RouterLink>
        <div class="flex flex-wrap items-center gap-4">
          <span class="inline-flex size-14 shrink-0 items-center justify-center rounded-2xl bg-foreground text-lg font-semibold text-background" aria-hidden="true">{{ monogram(organization.name) }}</span>
          <div class="flex min-w-0 flex-1 flex-col gap-2">
            <div class="flex flex-wrap items-center gap-2.5">
              <h1 class="m-0 text-2xl font-semibold tracking-tight">{{ organization.name }}</h1>
              <StatusBadge v-if="status" :tone="status.tone" data-test="organization-status">{{ status.label }}</StatusBadge>
              <StatusBadge v-if="!organization.isActive" tone="neutral">Inactive</StatusBadge>
            </div>
            <div class="flex flex-wrap gap-1.5 text-xs">
              <span class="inline-flex h-6 items-center rounded-full border px-2.5">{{ organization.slug }}</span>
              <span class="inline-flex h-6 items-center rounded-full border px-2.5">{{ organization.countryName }}<template v-if="organization.currency"> · {{ organization.currency }}</template></span>
              <span v-if="owner" class="inline-flex h-6 items-center rounded-full border px-2.5">Owner {{ owner.firstName }} {{ owner.lastName }}</span>
              <span class="inline-flex h-6 items-center rounded-full border px-2.5">Created {{ formatDate(organization.createdAt) }}</span>
            </div>
          </div>
        </div>
      </div>

      <div class="grid gap-3 sm:grid-cols-2 xl:grid-cols-4" data-test="tiles">
        <Card class="gap-1.5 p-4">
          <span class="text-xs text-muted-foreground">Plan</span>
          <span class="flex flex-wrap items-center gap-2 text-base font-semibold">
            {{ subscription?.planName ?? 'No plan' }}
            <LabelCapsule v-if="subscription?.isUnrestricted">Internal</LabelCapsule>
          </span>
          <span v-if="subscription" class="text-xs text-muted-foreground">{{ subscription.amount ? `${money(subscription.amount)} ${subscription.interval === 'Monthly' ? 'a month' : 'a year'}` : 'Free' }}</span>
        </Card>
        <Card class="gap-1.5 p-4">
          <span class="text-xs text-muted-foreground">{{ trialLeft !== null ? 'Trial' : 'Current period' }}</span>
          <template v-if="trialLeft !== null">
            <span class="text-base font-semibold tabular-nums">{{ trialLeft }} {{ trialLeft === 1 ? 'day' : 'days' }} left</span>
            <div class="h-1.5 overflow-hidden rounded-full bg-muted" role="progressbar" :aria-valuenow="trialDays - trialLeft" aria-valuemin="0" :aria-valuemax="trialDays" aria-label="Trial used">
              <div class="h-full rounded-full bg-foreground" :style="{ width: `${Math.min(100, ((trialDays - trialLeft) / trialDays) * 100)}%` }" />
            </div>
            <span class="text-xs text-muted-foreground">Ends {{ formatDay(subscription!.trialEndsAt) }}</span>
          </template>
          <template v-else-if="subscription">
            <span class="text-base font-semibold">{{ formatDay(subscription.currentPeriodStart) }} – {{ formatDay(subscription.currentPeriodLastDay) }}</span>
            <span class="text-xs text-muted-foreground">{{ subscription.interval === 'Monthly' ? 'Monthly' : 'Yearly' }}</span>
          </template>
          <span v-else class="text-base font-semibold">—</span>
        </Card>
        <Card class="gap-1.5 p-4">
          <span class="text-xs text-muted-foreground">Next invoice due</span>
          <template v-if="organization.nextInvoice">
            <span class="text-base font-semibold tabular-nums">{{ formatMoney(organization.nextInvoice.total, organization.nextInvoice.currency) }}</span>
            <span class="text-xs text-muted-foreground">{{ organization.nextInvoice.number }}, due {{ formatDay(organization.nextInvoice.dueOn) }}</span>
          </template>
          <template v-else>
            <span class="text-base font-semibold">Nothing owed</span>
            <span v-if="subscription" class="text-xs text-muted-foreground">Renews after {{ formatDay(subscription.currentPeriodLastDay) }}</span>
          </template>
        </Card>
        <Card class="gap-1.5 p-4">
          <span class="text-xs text-muted-foreground">Applications</span>
          <span class="text-base font-semibold tabular-nums">{{ organization.applications.filter(item => item.inPlan).length }} in the plan</span>
          <span class="truncate text-xs text-muted-foreground">{{ organization.applications.filter(item => item.inPlan).map(item => item.name).join(', ') || 'None' }}</span>
        </Card>
      </div>

      <div role="tablist" aria-label="Organization" class="inline-flex max-w-full flex-wrap gap-1 self-start rounded-full bg-muted p-1">
        <button
          v-for="(item, index) in tabs"
          :id="`tab-${item.key}`"
          :key="item.key"
          type="button"
          role="tab"
          :aria-selected="tab === item.key"
          :aria-controls="`panel-${item.key}`"
          :tabindex="tab === item.key ? 0 : -1"
          :class="['inline-flex h-8 items-center gap-1.5 rounded-full px-3.5 text-sm whitespace-nowrap', tab === item.key ? 'bg-card font-medium shadow-sm' : 'text-muted-foreground hover:text-foreground']"
          :data-test="`tab-${item.key}`"
          @click="tab = item.key"
          @keydown="moveTab($event, index)"
        >
          {{ item.label }}
          <span v-if="item.count !== null" class="rounded-full bg-muted px-1.5 text-xs tabular-nums">{{ item.count }}</span>
        </button>
      </div>

      <section :id="`panel-${tab}`" role="tabpanel" :aria-labelledby="`tab-${tab}`">
        <!-- Overview -->
        <div v-if="tab === 'overview'" class="grid gap-4 lg:grid-cols-[1fr_340px]">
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
                <button v-if="subscription" type="button" class="text-[13px] text-muted-foreground hover:text-foreground hover:underline" @click="tab = 'subscription'">View</button>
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

        <!-- Subscription -->
        <div v-else-if="tab === 'subscription'">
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
              <h2 class="m-0 border-b px-5 py-3 text-sm font-semibold">{{ application.name }}</h2>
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
            </Card>
            <p class="m-0 text-[13px] text-muted-foreground">
              The subscription keeps its own copy of the plan, so later changes to {{ subscription.planName }} don’t change what this organization gets until it renews.
            </p>
          </div>
        </div>

        <!-- Invoices -->
        <div v-else-if="tab === 'invoices'">
          <AppAlert v-if="invoicesError" variant="danger" :title="invoicesError">
            <template #action>
              <Button variant="outline" size="sm" @click="loadInvoices">Try again</Button>
            </template>
          </AppAlert>
          <div v-else-if="!invoices" class="flex flex-col gap-2" role="status" aria-label="Loading invoices">
            <Skeleton v-for="item in 3" :key="item" class="h-12 w-full" />
          </div>
          <EmptyState v-else-if="!invoices.length" title="No invoices yet" />
          <Card v-else class="gap-0 overflow-x-auto p-0">
            <table class="w-full border-collapse text-sm">
              <thead>
                <tr class="border-b text-left text-xs text-muted-foreground">
                  <th class="px-5 py-2.5 font-medium">Invoice</th>
                  <th class="px-3 py-2.5 font-medium">Kind</th>
                  <th class="px-3 py-2.5 font-medium">Status</th>
                  <th class="px-3 py-2.5 font-medium">Period</th>
                  <th class="px-3 py-2.5 font-medium">Issued</th>
                  <th class="px-3 py-2.5 font-medium">Due</th>
                  <th class="px-3 py-2.5 text-right font-medium">Total</th>
                  <th class="w-12 px-3 py-2.5"><span class="sr-only">View</span></th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="invoice in invoices" :key="invoice.id" class="border-b last:border-b-0">
                  <td class="px-5 py-3 font-medium tabular-nums">{{ invoice.number }}</td>
                  <td class="px-3 py-3">{{ invoiceKindLabels[invoice.kind] }}</td>
                  <td class="px-3 py-3"><span class="inline-flex items-center gap-2"><StatusDot :tone="invoiceStatus(invoice.status).tone" />{{ invoiceStatus(invoice.status).label }}</span></td>
                  <td class="px-3 py-3 whitespace-nowrap">{{ formatDay(invoice.periodStart) }} – {{ formatDay(invoice.periodLastDay) }}</td>
                  <td class="px-3 py-3 whitespace-nowrap">{{ formatDay(invoice.issuedAt) }}</td>
                  <td class="px-3 py-3 whitespace-nowrap">{{ formatDay(invoice.dueOn) }}</td>
                  <td class="px-3 py-3 text-right tabular-nums">{{ formatMoney(invoice.total, invoice.currency) }}</td>
                  <td class="px-3 py-3 text-right">
                    <Tooltip>
                      <TooltipTrigger as-child>
                        <Button variant="ghost" size="icon-sm" class="rounded-full" :aria-label="`View invoice ${invoice.number}`" :data-test="`view-${invoice.number}`" @click="openInvoice = invoice.id">
                          <Info />
                        </Button>
                      </TooltipTrigger>
                      <TooltipContent>View invoice</TooltipContent>
                    </Tooltip>
                  </td>
                </tr>
              </tbody>
            </table>
          </Card>
        </div>

        <!-- Users -->
        <div v-else-if="tab === 'users'" class="flex flex-col gap-3">
          <Card class="gap-0 p-0">
            <ul class="m-0 flex list-none flex-col divide-y p-0">
              <li v-for="user in organization.users" :key="user.id" class="flex flex-wrap items-center gap-3 px-5 py-3.5">
                <UserAvatar :first-name="user.firstName" :last-name="user.lastName" :email="user.email" />
                <span class="flex min-w-0 flex-1 flex-col">
                  <span class="text-sm font-medium">{{ user.firstName }} {{ user.lastName }}</span>
                  <span class="text-[13px] text-muted-foreground">{{ user.email }}</span>
                </span>
                <LabelCapsule v-if="user.isOwner">Owner</LabelCapsule>
                <span class="text-xs text-muted-foreground">Added {{ formatDate(user.addedAt) }}</span>
              </li>
            </ul>
          </Card>
          <p class="m-0 text-[13px] text-muted-foreground">Organizations have no roles in billing. Each application manages its own users and roles.</p>
        </div>

        <!-- Applications -->
        <div v-else class="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
          <Card v-for="application in organization.applications" :key="application.applicationId" class="gap-2 p-5">
            <span class="flex items-center justify-between gap-2">
              <span class="text-sm font-semibold">{{ application.name }}</span>
              <span class="text-xs text-muted-foreground">{{ application.inPlan ? 'In the plan' : 'Not in the plan' }}</span>
            </span>
            <span class="inline-flex items-center gap-2 text-[13px]">
              <StatusDot :tone="application.externalOrganizationId ? 'success' : 'neutral'" />
              {{ application.externalOrganizationId ? 'Created in the application' : 'Not created yet' }}
            </span>
          </Card>
          <p class="m-0 text-[13px] text-muted-foreground sm:col-span-2 xl:col-span-3">Linking organizations to the applications comes later: they aren’t created in the products yet.</p>
        </div>
      </section>

      <InvoiceDialog :organization-id="organization.id" :invoice-id="openInvoice" @close="openInvoice = null" />
    </template>
  </div>
</template>
