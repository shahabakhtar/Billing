<script setup lang="ts">
import type { OrganizationDetails } from '@/services/organizations'
import { ChevronDown, ChevronLeft, Ellipsis } from '@lucide/vue'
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
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { formatDate } from '@/lib/date'
import { pageError } from '@/lib/forms'
import { formatMoney } from '@/lib/format/money'
import { Permissions } from '@/lib/permissions'
import { getOrganization } from '@/services/organizations'
import { useAuthStore } from '@/stores/auth'
import RecordPaymentDialog from '@/views/admin/invoices/components/dialogs/RecordPaymentDialog.vue'
import BuyExtrasDialog from '../components/dialogs/BuyExtrasDialog.vue'
import InvoiceDialog from '../components/dialogs/InvoiceDialog.vue'
import OrganizationInvoicesTab from '../components/OrganizationInvoicesTab.vue'
import OrganizationLedgerTab from '../components/OrganizationLedgerTab.vue'
import {
  companySizeOptions,
  daysUntil,
  formatDay,
  industryOptions,
  invoiceKindLabels,
  labelOf,
  monogram,
  referralOptions,
  subscriptionStatus,
} from '../organizationOptions'

/** One organization: its subscription status, details, subscription with its copy of the plan, invoices, payments, users and applications. Read only. */
const props = defineProps<{ id: string }>()

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()

const organization = ref<OrganizationDetails | null>(null)
const loading = ref(true)
const loadError = ref<string | null>(null)

const openInvoice = ref<string | null>(null)
const paying = ref<string | null>(null)
const buyingExtras = ref(false)
const statusOpen = ref(true)
const closedApplications = ref(new Set<string>())
const usersApplication = ref<string>('all')
const moreSection = ref<'activity' | 'notes'>('activity')

async function load() {
  loading.value = true
  loadError.value = null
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

watch(() => props.id, load, { immediate: true })

type TabKey = 'overview' | 'subscription' | 'invoices' | 'payments' | 'users' | 'applications' | 'more'
const tabKeys: TabKey[] = ['overview', 'subscription', 'invoices', 'payments', 'users', 'applications', 'more']
const isTab = (value: unknown): value is TabKey => tabKeys.includes(value as TabKey)
const tab = ref<TabKey>(isTab(route.query.tab) ? route.query.tab : 'overview')

watch(tab, (value) => {
  if (route.query.tab !== value) void router.replace({ query: { ...route.query, tab: value === 'overview' ? undefined : value } })
}, { immediate: true })

const tabs = computed(() => {
  const value = organization.value
  return [
    { key: 'overview' as TabKey, label: 'Overview', count: null },
    { key: 'subscription' as TabKey, label: 'Subscription', count: null },
    { key: 'invoices' as TabKey, label: 'Invoices', count: value?.invoiceCount ?? null },
    { key: 'payments' as TabKey, label: 'Payments', count: null },
    { key: 'users' as TabKey, label: 'Users', count: value?.users.length ?? null },
    { key: 'applications' as TabKey, label: 'Applications', count: value?.applications.filter(item => item.inPlan).length ?? null },
    { key: 'more' as TabKey, label: 'More', count: null },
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
const ended = computed(() => !subscription.value || subscription.value.status === 'Cancelled')
const canBuyExtras = computed(() => subscription.value?.status === 'Active')
const changingPlan = computed(() => subscription.value?.status === 'Active' || subscription.value?.status === 'Trialing' || subscription.value?.status === 'Grace')
const endedBecause = { NotPaid: 'the invoice was not paid', PlanChanged: 'the plan was changed', StoppedByAdmin: 'it was stopped by an admin', PlanDoesNotFit: 'the plan no longer fits their usage', PlanUnavailable: 'the plan is no longer available to them' }
const endedText = computed(() => {
  const reason = subscription.value?.cancellationReason
  return reason ? `Cancelled because ${endedBecause[reason]}.` : ''
})
const invoiceName = computed(() => `${invoiceKindLabels[organization.value?.nextInvoice?.kind ?? 'First']} invoice`)
const planApplications = computed(() => organization.value?.applications.filter(item => item.inPlan) ?? [])
const days = (count: number) => `${count} ${count === 1 ? 'day' : 'days'}`
const dayOnly = (value: string) => new Date(`${value.slice(0, 10)}T00:00:00`).getTime()
const today = () => { const now = new Date(); return new Date(now.getFullYear(), now.getMonth(), now.getDate()).getTime() }

interface StatusCard { title: string, remaining: string, text: string, start: string, end: string, percent: number }

const statusCard = computed<StatusCard | null>(() => {
  const value = subscription.value
  if (!value || ended.value) return null
  const trialing = value.status === 'Trialing' && !!value.trialEndsAt
  const start = trialing ? value.startedAt : value.currentPeriodStart
  const end = trialing ? value.trialEndsAt! : value.currentPeriodLastDay
  const total = Math.max(1, Math.round((dayOnly(end) - dayOnly(start)) / 86_400_000))
  const used = Math.min(total, Math.max(0, Math.round((today() - dayOnly(start)) / 86_400_000)))
  const left = daysUntil(end)
  const percent = Math.round((used / total) * 100)
  if (trialing) {
    return {
      title: `${total}-day trial period`,
      remaining: `${days(left)} remaining`,
      text: 'Paying the first invoice ends the trial and starts the subscription at once. Extras bought are usable once it is paid.',
      start,
      end,
      percent,
    }
  }
  const state = status.value!.label
  const text: Record<string, string> = {
    Active: 'The subscription is paid and running.',
    Pending: 'Waiting for the first payment. There is no access until the invoice is paid.',
    Grace: 'A renewal invoice is due. The organization keeps access until the due date; if it is not paid by then, the subscription is cancelled.',
    Unpaid: 'A renewal was not paid. There is no access until it is paid.',
  }
  return { title: `${state} subscription`, remaining: `${days(left)} left in this period`, text: text[state] ?? '', start, end, percent }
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

function usable(feature: { kind: string, isEnabled: boolean, isUnlimited: boolean, quantity?: number | null, activeExtra: number }) {
  if (!feature.isEnabled) return 'Not included'
  if (feature.kind === 'Boolean') return 'Included'
  if (feature.isUnlimited) return 'Unlimited'
  return `${(feature.quantity ?? 0) + feature.activeExtra}`
}

function applicationLimits(applicationId: string) {
  return subscription.value?.applications.find(item => item.applicationId === applicationId)?.features.filter(feature => feature.kind !== 'Boolean' && feature.isEnabled) ?? []
}

function toggleApplication(applicationId: string) {
  if (!closedApplications.value.delete(applicationId)) closedApplications.value.add(applicationId)
}

function applicationSummary(application: { features: { isEnabled: boolean, pendingExtra: number }[] }) {
  const count = application.features.filter(feature => feature.isEnabled).length
  const waiting = application.features.reduce((sum, feature) => sum + feature.pendingExtra, 0)
  return `${count} ${count === 1 ? 'feature' : 'features'} included${waiting ? ` · +${waiting} waiting for payment` : ''}`
}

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
        <div class="flex items-start gap-3">
          <div class="flex min-w-0 flex-1 items-start gap-4">
            <span class="inline-flex size-14 shrink-0 items-center justify-center rounded-2xl bg-foreground text-lg font-semibold text-background" aria-hidden="true">{{ monogram(organization.name) }}</span>
            <div class="flex min-w-0 flex-1 flex-col gap-2 overflow-hidden">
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
          <DropdownMenu>
            <DropdownMenuTrigger as-child>
              <Button variant="outline" size="icon" class="shrink-0" aria-label="Organization actions" data-test="organization-actions">
                <Ellipsis />
              </Button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end" class="min-w-[220px]">
              <DropdownMenuItem
                v-if="auth.can(Permissions.PaymentsRecord)"
                :disabled="!organization.nextInvoice"
                data-test="record-payment"
                @select="paying = organization.nextInvoice?.id ?? null"
              >
                <span class="flex flex-col"><span>Record payment</span><span v-if="!organization.nextInvoice" class="text-xs text-muted-foreground">Nothing is owed</span></span>
              </DropdownMenuItem>
              <DropdownMenuItem
                v-if="auth.can(Permissions.InvoicesCreate)"
                :disabled="!canBuyExtras"
                data-test="buy-extras"
                @select="buyingExtras = true"
              >
                <span class="flex flex-col"><span>Buy extras</span><span v-if="!canBuyExtras" class="text-xs text-muted-foreground">Only for an active subscription</span></span>
              </DropdownMenuItem>
              <DropdownMenuItem
                v-if="changingPlan && auth.can(Permissions.OrganizationsCreate)"
                data-test="choose-plan"
                @select="router.push({ name: 'organization-choose-plan', params: { id: organization.id } })"
              >
                Change plan
              </DropdownMenuItem>
              <DropdownMenuSeparator />
              <DropdownMenuItem disabled data-test="edit-organization">
                <span class="flex flex-col"><span>Edit</span><span class="text-xs text-muted-foreground">Comes with a later update</span></span>
              </DropdownMenuItem>
            </DropdownMenuContent>
          </DropdownMenu>
        </div>
      </div>

      <AppAlert v-if="ended" variant="attention" :title="subscription ? 'This subscription has ended.' : 'This organization has no plan yet.'" data-test="no-plan-banner">
        <p v-if="endedText" class="m-0 text-[13px]">{{ endedText }}</p>
      </AppAlert>

      <Card class="gap-0 p-0" data-test="status-card">
        <button
          type="button"
          class="flex w-full items-center gap-3 px-5 py-3.5 text-left"
          :aria-expanded="statusOpen"
          aria-controls="status-card-body"
          data-test="status-toggle"
          @click="statusOpen = !statusOpen"
        >
          <span class="flex min-w-0 flex-1 flex-wrap items-baseline gap-x-3 gap-y-0.5">
            <span class="text-base font-semibold">{{ statusCard?.title ?? (subscription ? 'Subscription ended' : 'No plan yet') }}</span>
            <span v-if="statusCard" class="text-sm text-muted-foreground">{{ statusCard.remaining }}</span>
            <span v-if="!statusOpen && organization.nextInvoice" class="text-[13px] text-muted-foreground" data-test="status-summary">
              {{ invoiceName }} {{ formatMoney(organization.nextInvoice.total, organization.nextInvoice.currency) }}, due {{ formatDay(organization.nextInvoice.dueOn) }}
            </span>
          </span>
          <ChevronDown :class="['size-4 shrink-0 text-muted-foreground transition-transform', statusOpen && 'rotate-180']" aria-hidden="true" />
        </button>
        <div v-show="statusOpen" id="status-card-body" class="grid gap-5 border-t px-5 py-4 lg:grid-cols-[1fr_300px]" data-test="status-body">
          <div class="flex flex-col gap-3">
            <p class="m-0 text-sm text-muted-foreground">{{ statusCard?.text ?? 'There is no active subscription, so nothing is being billed.' }}</p>
            <template v-if="statusCard">
              <div class="h-2 overflow-hidden rounded-full bg-muted" role="progressbar" :aria-valuenow="statusCard.percent" aria-valuemin="0" aria-valuemax="100" :aria-label="statusCard.title">
                <div class="h-full rounded-full bg-foreground" :style="{ width: `${statusCard.percent}%` }" />
              </div>
              <div class="flex justify-between text-xs text-muted-foreground tabular-nums">
                <span>{{ formatDay(statusCard.start) }}</span>
                <span>Today · {{ formatDay(new Date().toISOString()) }}</span>
                <span>{{ formatDay(statusCard.end) }}</span>
              </div>
            </template>
          </div>
          <dl class="m-0 grid grid-cols-2 gap-4 lg:border-l lg:pl-5">
            <div class="flex flex-col gap-0.5">
              <dt class="text-xs text-muted-foreground">{{ invoiceName }}</dt>
              <dd v-if="organization.nextInvoice" class="m-0 flex flex-col">
                <span class="text-base font-semibold tabular-nums">{{ formatMoney(organization.nextInvoice.total, organization.nextInvoice.currency) }}</span>
                <span class="text-xs text-muted-foreground">Due {{ formatDay(organization.nextInvoice.dueOn) }} · {{ organization.nextInvoice.number }}</span>
              </dd>
              <dd v-else class="m-0 text-base font-semibold">Nothing owed</dd>
            </div>
            <div class="flex flex-col gap-0.5">
              <dt class="text-xs text-muted-foreground">Applications</dt>
              <dd class="m-0 flex flex-col">
                <span class="text-base font-semibold tabular-nums">{{ planApplications.length }}</span>
                <span class="text-xs text-muted-foreground">{{ planApplications.map(item => item.name).join(', ') || 'None' }}</span>
              </dd>
            </div>
          </dl>
        </div>
      </Card>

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

        <!-- Invoices -->
        <OrganizationInvoicesTab v-else-if="tab === 'invoices'" :organization-id="organization.id" @reload="load" />

        <!-- Payments -->
        <OrganizationLedgerTab v-else-if="tab === 'payments'" :organization-id="organization.id" @view="openInvoice = $event" />

        <!-- Users -->
        <div v-else-if="tab === 'users'" class="flex flex-col gap-3">
          <div role="radiogroup" aria-label="Show users of" class="flex flex-wrap gap-2" data-test="users-switch">
            <button
              v-for="option in [{ id: 'all', name: 'All' }, ...planApplications.map(item => ({ id: item.applicationId, name: item.name }))]"
              :key="option.id"
              type="button"
              role="radio"
              :aria-checked="usersApplication === option.id"
              :class="['inline-flex h-9 items-center rounded-full border px-3.5 text-sm', usersApplication === option.id ? 'border-foreground bg-foreground text-background' : 'bg-card hover:border-muted-foreground']"
              :data-test="`users-${option.id}`"
              @click="usersApplication = option.id"
            >
              {{ option.name }}
            </button>
          </div>
          <Card v-if="usersApplication === 'all'" class="gap-0 p-0">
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
          <EmptyState v-else :title="`No ${planApplications.find(item => item.applicationId === usersApplication)?.name ?? ''} users yet`" description="Empty until T31, T32: the application’s own users are not linked to billing yet." />
          <p class="m-0 text-[13px] text-muted-foreground">Organizations have no roles in billing. Each application manages its own users and roles.</p>
        </div>

        <!-- Applications -->
        <div v-else-if="tab === 'applications'" class="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
          <Card v-for="application in organization.applications" :key="application.applicationId" class="gap-3 p-5" :data-test="`application-${application.name}`">
            <span class="flex items-center justify-between gap-2">
              <span class="text-sm font-semibold">{{ application.name }}</span>
              <span class="text-xs text-muted-foreground">{{ application.inPlan ? 'In the plan' : 'Not in the plan' }}</span>
            </span>
            <span class="inline-flex items-center gap-2 text-[13px]">
              <StatusDot :tone="application.externalOrganizationId ? 'success' : 'neutral'" />
              {{ application.externalOrganizationId ? 'Created in the application' : 'Not created yet' }}
            </span>
            <span class="flex items-center justify-between gap-2 border-t pt-3 text-[13px]">
              <span class="text-muted-foreground">Users</span>
              <span class="tabular-nums">0 <span class="text-xs text-muted-foreground">(empty until T31, T32)</span></span>
            </span>
            <ul v-if="application.inPlan && applicationLimits(application.applicationId).length" class="m-0 flex list-none flex-col gap-1.5 p-0 text-[13px]">
              <li v-for="limit in applicationLimits(application.applicationId)" :key="limit.applicationFeatureId" class="flex items-center justify-between gap-2">
                <span class="text-muted-foreground">{{ limit.name }}</span>
                <span class="tabular-nums">Not reported yet <span class="text-xs text-muted-foreground">· limit {{ usable(limit) }}</span></span>
              </li>
            </ul>
          </Card>
          <p class="m-0 text-[13px] text-muted-foreground sm:col-span-2 xl:col-span-3">Linking organizations to the applications comes later: they aren’t created in the products yet.</p>
        </div>

        <!-- More -->
        <div v-else class="flex flex-col gap-3">
          <div role="radiogroup" aria-label="More" class="flex flex-wrap gap-2" data-test="more-switch">
            <button
              v-for="option in [{ id: 'activity', name: 'Activity log' }, { id: 'notes', name: 'Notes' }] as const"
              :key="option.id"
              type="button"
              role="radio"
              :aria-checked="moreSection === option.id"
              :class="['inline-flex h-9 items-center rounded-full border px-3.5 text-sm', moreSection === option.id ? 'border-foreground bg-foreground text-background' : 'bg-card hover:border-muted-foreground']"
              :data-test="`more-${option.id}`"
              @click="moreSection = option.id"
            >
              {{ option.name }}
            </button>
          </div>
          <Card class="p-0">
            <EmptyState v-if="moreSection === 'activity'" title="No activity recorded yet" description="Plan changes, invoices and payments will be listed here, with who did them, once they are recorded." />
            <EmptyState v-else title="No notes yet" description="Internal notes about this customer will go here in a later update." />
          </Card>
        </div>
      </section>

      <InvoiceDialog :organization-id="organization.id" :invoice-id="openInvoice" @close="openInvoice = null" />
      <RecordPaymentDialog :invoice-id="paying" @close="paying = null" @recorded="load" />
      <BuyExtrasDialog :open="buyingExtras" :organization-id="organization.id" :organization-name="organization.name" @close="buyingExtras = false" @bought="load" />
    </template>
  </div>
</template>
