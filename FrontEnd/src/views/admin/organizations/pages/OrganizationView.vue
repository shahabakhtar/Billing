<script setup lang="ts">
import type { OrganizationDetails } from '@/services/organizations'
import { ChevronDown, ChevronLeft, Ellipsis } from '@lucide/vue'
import { computed, provide, ref, watch } from 'vue'
import { RouterLink, RouterView, useRoute, useRouter } from 'vue-router'
import StatusBadge from '@/components/display/StatusBadge.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import ServerErrorState from '@/components/feedback/ServerErrorState.vue'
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
import { organizationDetailKey } from '../detail/organizationDetail'
import { organizationTabs } from '../detail/organizationTabs'
import {
  daysUntil,
  formatDay,
  invoiceKindLabels,
  monogram,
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

async function load() {
  if (!organization.value) loading.value = true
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

provide(organizationDetailKey, {
  organization,
  reload: load,
  openInvoice: (invoiceId) => { openInvoice.value = invoiceId },
})

const tab = computed(() => organizationTabs.find(item => item.name === route.name)?.key ?? 'overview')

const tabs = computed(() => {
  const value = organization.value
  return organizationTabs.map(item => ({
    ...item,
    count: item.key === 'invoices'
      ? value?.invoiceCount ?? null
      : item.key === 'users'
        ? value?.users.length ?? null
        : item.key === 'applications'
          ? value?.applications.filter(application => application.inPlan).length ?? null
          : null,
  }))
})

function moveTab(event: KeyboardEvent, index: number) {
  const step = event.key === 'ArrowRight' ? 1 : event.key === 'ArrowLeft' ? -1 : 0
  if (!step) return
  event.preventDefault()
  const next = tabs.value[(index + step + tabs.value.length) % tabs.value.length]!
  void router.push({ name: next.name, params: { id: props.id } })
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

    <ServerErrorState v-else-if="loadError" :title="loadError" @retry="load" />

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
        <RouterLink
          v-for="(item, index) in tabs"
          :id="`tab-${item.key}`"
          :key="item.key"
          :to="{ name: item.name, params: { id: organization.id } }"
          role="tab"
          :aria-selected="tab === item.key"
          :aria-controls="`panel-${item.key}`"
          :tabindex="tab === item.key ? 0 : -1"
          :class="['inline-flex h-8 items-center gap-1.5 rounded-full px-3.5 text-sm whitespace-nowrap', tab === item.key ? 'bg-card font-medium shadow-sm' : 'text-muted-foreground hover:text-foreground']"
          :data-test="`tab-${item.key}`"
          @keydown="moveTab($event, index)"
        >
          {{ item.label }}
          <span v-if="item.count !== null" class="rounded-full bg-muted px-1.5 text-xs tabular-nums">{{ item.count }}</span>
        </RouterLink>
      </div>

      <section :id="`panel-${tab}`" role="tabpanel" :aria-labelledby="`tab-${tab}`">
        <RouterView />
      </section>

      <InvoiceDialog :organization-id="organization.id" :invoice-id="openInvoice" @close="openInvoice = null" />
      <RecordPaymentDialog :invoice-id="paying" @close="paying = null" @recorded="load" />
      <BuyExtrasDialog :open="buyingExtras" :organization-id="organization.id" :organization-name="organization.name" @close="buyingExtras = false" @bought="load" />
    </template>
  </div>
</template>
