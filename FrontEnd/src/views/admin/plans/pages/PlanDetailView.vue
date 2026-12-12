<script setup lang="ts">
import type { PlanDetails, PlanFeature, PlanPrice, PlanPrices, PublishCheck } from '@/services/plans'
import { ChevronLeft, Clock, Info, LoaderCircle, Plus } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { toast } from 'vue-sonner'
import LabelCapsule from '@/components/display/LabelCapsule.vue'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import ConfirmDialog from '@/components/feedback/ConfirmDialog.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { formatDate, formatDateTime } from '@/lib/date'
import { pageError as pageMessage } from '@/lib/forms'
import { Permissions } from '@/lib/permissions'
import {
  cancelScheduledPublish,
  deletePlan,
  getPlan,
  getPlanPrices,
  getPublishCheck,
  publishPlan,
  schedulePublish,
  switchPlanOn,
  switchPriceOn,
} from '@/services/plans'
import { useAuthStore } from '@/stores/auth'
import FormSection from '../components/FormSection.vue'
import PlanOrganizations from '../components/PlanOrganizations.vue'
import PlanPriceTable from '../components/PlanPriceTable.vue'
import PriceAmountsDialog from '../components/dialogs/PriceAmountsDialog.vue'
import PriceSwitchOffDialog from '../components/dialogs/PriceSwitchOffDialog.vue'
import SchedulePublishDialog from '../components/dialogs/SchedulePublishDialog.vue'
import SwitchPlanOffDialog from '../components/dialogs/SwitchPlanOffDialog.vue'
import { stepFromCheck } from '../planForm'

/** One plan, read-only, with its actions: publish, switch off or on, prices changed one at a time, delete a draft. */
const props = defineProps<{ id: string }>()

const router = useRouter()
const auth = useAuthStore()

const plan = ref<PlanDetails | null>(null)
const prices = ref<PlanPrices | null>(null)
const check = ref<PublishCheck | null>(null)
const loading = ref(true)
const loadError = ref<string | null>(null)
const busy = ref(false)
const pageError = ref<string | null>(null)
const publishTried = ref(false)

const published = computed(() => plan.value?.currentVersion.status === 'Published')
const internal = computed(() => !!plan.value?.isUnrestricted)
const canEdit = computed(() => !internal.value && auth.can(Permissions.PlansUpdate))
const canPublish = computed(() => !internal.value && auth.can(Permissions.PlansPublish))
const canDelete = computed(() => !!plan.value && !internal.value && !published.value && !plan.value.hasSubscriptions && auth.can(Permissions.PlansDelete))
const editablePrices = computed(() => published.value && canEdit.value)
const scheduledAt = computed(() => plan.value?.currentVersion.publishScheduledAt ?? null)

async function load(quiet = false) {
  if (!quiet) loading.value = true
  loadError.value = null
  try {
    const [details, priceInfo] = await Promise.all([getPlan(props.id), getPlanPrices(props.id)])
    plan.value = details
    prices.value = priceInfo
    check.value = details.currentVersion.status === 'Published' ? null : await getPublishCheck(props.id).catch(() => null)
  }
  catch (failure) {
    if (quiet) pageError.value = pageMessage(failure, 'Couldn\'t reload the plan. Please try again.')
    else loadError.value = pageMessage(failure, 'Couldn\'t load the plan. Please try again.') ?? 'Couldn\'t load the plan. Please try again.'
  }
  finally {
    loading.value = false
  }
}
watch(() => props.id, () => load(), { immediate: true })

const reload = () => load(true)

const details = computed(() => {
  const value = plan.value
  if (!value) return []
  const trial = value.currentVersion.trialDays
  return [
    { title: 'Plan details', description: 'What admins and customers see when choosing a plan.', rows: [
      ['Name', value.name],
      ['Code', value.code],
      ['Description', value.description || 'No description'],
      ['Who can choose it', value.isPublic ? 'Customers and admins' : 'Admins only'],
    ] },
    { title: 'Billing', description: value.hasSubscriptions ? 'Fixed now that organizations have subscribed.' : 'Fixed once an organization subscribes.', rows: [
      ['Interval', value.interval],
      ['Free trial', trial ? `${trial} days, once per organization` : 'No trial'],
      ['How users are sold', value.currentVersion.seatBillingModel === 'PerSeat'
        ? 'Per seat: priced by the user, the included users are the minimum paid for'
        : 'Bundle: a set number of users, more added in packs'],
    ] },
  ]
})

function included(feature: PlanFeature) {
  if (feature.kind === 'Boolean') return 'Included'
  if (feature.isUnlimited) return 'Unlimited'
  return String(feature.quantity ?? 0)
}
function extrasText(feature: PlanFeature) {
  if (feature.kind === 'Boolean' || feature.isUnlimited) return '—'
  if (!feature.maxAdditionalQuantity) return 'No extras'
  return `Packs of ${feature.additionalQuantityStep}, up to ${feature.maxAdditionalQuantity} more`
}
const applications = computed(() => (plan.value?.currentVersion.applications ?? []).map(application => ({
  ...application,
  features: application.features.filter(feature => feature.isEnabled),
})))

const gatewayKinds = computed(() => Object.fromEntries((prices.value?.regions ?? [])
  .flatMap(region => region.gateways)
  .map(gateway => [gateway.id, gateway.isCash ? 'Offline' : 'Online'])))

/** Regions with prices, the default first, with the enabled gateways that have none. */
const priceRegions = computed(() => {
  const info = prices.value
  if (!info) return []
  const current = info.prices.filter(price => !price.isReplaced)
  const ids = [...new Set(current.map(price => price.regionId))]
  return ids.map((regionId) => {
    const inRegion = current.filter(price => price.regionId === regionId)
    const region = info.regions.find(item => item.id === regionId)
    const first = inRegion[0]!
    return {
      id: regionId,
      region: { name: first.regionName, currency: first.currency, isDefault: !!region?.isDefault },
      prices: inRegion,
      missing: region ? region.gateways.filter(gateway => !inRegion.some(price => price.gatewayId === gateway.id)).map(gateway => ({ id: gateway.id, name: gateway.name })) : [],
    }
  }).sort((a, b) => Number(b.region.isDefault) - Number(a.region.isDefault))
})
const regionsWithoutPrices = computed(() => (prices.value?.regions ?? []).filter(region => !priceRegions.value.some(item => item.id === region.id)))

const priceDialog = ref<{ price?: PlanPrice, regionId?: string, gatewayId?: string } | null>(null)
const priceOff = ref<PlanPrice | null>(null)

async function priceOn(price: PlanPrice) {
  if (!plan.value) return
  pageError.value = null
  try {
    await switchPriceOn(plan.value.id, price.id, plan.value.rowVersion)
    toast.success(`${price.regionName} ${price.gatewayName} price switched on`)
    await reload()
  }
  catch (failure) {
    pageError.value = pageMessage(failure, 'Couldn\'t switch the price on. Please try again.')
  }
}

async function priceSaved() {
  priceDialog.value = null
  await reload()
}

async function publish() {
  if (!plan.value) return
  busy.value = true
  pageError.value = null
  publishTried.value = true
  try {
    await publishPlan(plan.value.id, plan.value.rowVersion)
    toast.success(`${plan.value.name} is published and on sale`)
    await reload()
  }
  catch (failure) {
    check.value = await getPublishCheck(plan.value.id).catch(() => null)
    if (!check.value?.problems.length) pageError.value = pageMessage(failure, 'Couldn\'t publish the plan. Please try again.')
  }
  finally {
    busy.value = false
  }
}

const scheduleOpen = ref(false)
const scheduleError = ref<string | null>(null)

async function schedule(publishAt: string) {
  if (!plan.value) return
  busy.value = true
  scheduleError.value = null
  try {
    await schedulePublish(plan.value.id, publishAt, plan.value.rowVersion)
    scheduleOpen.value = false
    toast.success(`${plan.value.name} will be published on ${formatDateTime(publishAt)}`)
    await reload()
  }
  catch (failure) {
    scheduleError.value = pageMessage(failure, 'Couldn\'t schedule the plan. Please try again.')
  }
  finally {
    busy.value = false
  }
}

async function cancelSchedule() {
  if (!plan.value) return
  busy.value = true
  try {
    await cancelScheduledPublish(plan.value.id, plan.value.rowVersion)
    toast.success('Schedule cancelled. The plan stays a draft.')
    await reload()
  }
  catch (failure) {
    pageError.value = pageMessage(failure, 'Couldn\'t cancel the schedule. Please try again.')
  }
  finally {
    busy.value = false
  }
}

const switchOffOpen = ref(false)

async function turnOn() {
  if (!plan.value) return
  busy.value = true
  pageError.value = null
  try {
    await switchPlanOn(plan.value.id, plan.value.rowVersion)
    toast.success(`${plan.value.name} is on sale again`)
    await reload()
  }
  catch (failure) {
    pageError.value = pageMessage(failure, 'Couldn\'t switch the plan on. Please try again.')
  }
  finally {
    busy.value = false
  }
}

const deleteOpen = ref(false)
const deleteError = ref<string | null>(null)

async function removeDraft() {
  if (!plan.value) return
  busy.value = true
  deleteError.value = null
  try {
    await deletePlan(plan.value.id, plan.value.rowVersion)
    toast.success(`${plan.value.name} deleted`)
    deleteOpen.value = false
    await router.push({ name: 'plans' })
  }
  catch (failure) {
    deleteError.value = pageMessage(failure, 'Couldn\'t delete the plan. Please try again.')
  }
  finally {
    busy.value = false
  }
}

const problemsShown = computed(() => publishTried.value && !published.value && !!check.value?.problems.length)
</script>

<template>
  <div class="flex flex-col gap-5">
    <div v-if="loading" class="flex flex-col gap-5" role="status" aria-label="Loading the plan" data-test="plan-loading">
      <div class="flex flex-wrap items-end justify-between gap-3">
        <div class="flex flex-col gap-2.5">
          <Skeleton class="h-3.5 w-16" />
          <Skeleton class="h-7 w-56" />
          <div class="flex gap-2.5">
            <Skeleton class="h-4 w-20" />
            <Skeleton class="h-6 w-16 rounded-full" />
            <Skeleton class="h-4 w-36" />
          </div>
        </div>
        <div class="flex gap-2.5">
          <Skeleton class="h-[38px] w-24 rounded-lg" />
          <Skeleton class="h-[38px] w-20 rounded-lg" />
        </div>
      </div>
      <Card class="flex flex-col gap-6 p-5 md:p-6">
          <div v-for="section in 2" :key="section" class="grid gap-4 border-t pt-6 first:border-t-0 first:pt-0 md:grid-cols-[minmax(200px,280px)_1fr] md:gap-10">
            <div class="flex flex-col gap-2">
              <Skeleton class="h-4 w-36" />
              <Skeleton class="h-3 w-52" />
            </div>
            <div class="flex flex-col gap-3.5">
              <div v-for="row in 3" :key="row" class="grid gap-2 md:grid-cols-[minmax(140px,200px)_1fr]">
                <Skeleton class="h-4 w-24" />
                <Skeleton class="h-4 w-full max-w-72" />
              </div>
            </div>
          </div>
          <div v-for="section in 2" :key="section" class="grid gap-4 border-t pt-6 first:border-t-0 first:pt-0 md:grid-cols-[minmax(200px,280px)_1fr] md:gap-10">
            <div class="flex flex-col gap-2">
              <Skeleton class="h-4 w-36" />
              <Skeleton class="h-3 w-52" />
            </div>
            <Skeleton class="h-40 rounded-xl" />
          </div>
      </Card>
    </div>

    <AppAlert v-else-if="loadError" variant="danger" :title="loadError">
      <template #action>
        <Button variant="outline" size="sm" @click="load()">Try again</Button>
      </template>
    </AppAlert>

    <template v-else-if="plan && prices">
      <div class="flex flex-wrap items-end justify-between gap-3">
        <div>
          <RouterLink :to="{ name: 'plans' }" class="mb-2 inline-flex items-center gap-1.5 text-[13px] text-muted-foreground hover:text-foreground">
            <ChevronLeft class="size-3.5" aria-hidden="true" />Plans
          </RouterLink>
          <h1 class="text-2xl font-semibold tracking-tight">{{ plan.name }}</h1>
          <div class="mt-1.5 flex flex-wrap items-center gap-2.5 text-[13px] text-muted-foreground">
            <span class="inline-flex items-center gap-2 text-foreground">
              <StatusDot :tone="published ? 'success' : 'neutral'" />{{ published ? 'Published' : 'Draft' }}
            </span>
            <template v-if="published">
              <StatusCapsule :on="plan.isActive">{{ plan.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
              <LabelCapsule v-if="internal" data-test="internal-plan">Internal</LabelCapsule>
              <span v-if="plan.currentVersion.publishedAt">Published {{ formatDate(plan.currentVersion.publishedAt) }}</span>
              <span class="tabular-nums">{{ plan.currentSubscriptionCount }} {{ plan.currentSubscriptionCount === 1 ? 'subscription' : 'subscriptions' }}</span>
            </template>
            <span v-else>Not on sale. Saved {{ formatDateTime(plan.updatedAt ?? plan.createdAt) }}</span>
          </div>
        </div>

        <div class="flex w-full flex-wrap items-center gap-2.5 md:w-auto">
          <template v-if="!published">
            <Button v-if="canDelete" variant="ghost" class="flex-auto text-danger md:flex-none" :disabled="busy" data-test="delete-plan" @click="deleteError = null; deleteOpen = true">Delete draft</Button>
            <Button v-if="canEdit" variant="outline" class="flex-auto md:flex-none" as-child>
              <RouterLink :to="{ name: 'plan-edit', params: { id: plan.id } }" data-test="edit-plan">Edit</RouterLink>
            </Button>
            <template v-if="canPublish">
              <Button variant="outline" class="flex-auto md:flex-none" :disabled="busy" data-test="schedule" @click="scheduleError = null; scheduleOpen = true">Schedule</Button>
              <Button class="flex-auto md:flex-none" :disabled="busy" data-test="publish" @click="publish">
                <LoaderCircle v-if="busy" class="animate-spin" aria-hidden="true" />
                Publish
              </Button>
            </template>
          </template>
          <template v-else>
            <template v-if="canPublish">
              <Button v-if="plan.isActive" variant="outline" class="flex-auto md:flex-none" :disabled="busy" data-test="plan-switch-off" @click="switchOffOpen = true">Switch off</Button>
              <Button v-else variant="outline" class="flex-auto md:flex-none" :disabled="busy" data-test="plan-switch-on" @click="turnOn">Switch on</Button>
            </template>
            <Button v-if="canEdit" class="flex-auto md:flex-none" as-child>
              <RouterLink :to="{ name: 'plan-edit', params: { id: plan.id } }" data-test="edit-plan">Edit</RouterLink>
            </Button>
          </template>
        </div>
      </div>

      <AppAlert v-if="pageError" variant="danger" :title="pageError" />

      <div v-if="internal" class="flex flex-wrap items-center gap-3 rounded-xl border px-4 py-3 text-sm leading-normal" data-test="internal-note">
        <Info class="size-4.5 shrink-0" aria-hidden="true" />
        <span class="min-w-60 flex-1">Our internal plan: every application and feature is on, nothing is limited and it's free in every region. It's kept up to date automatically and can't be changed.</span>
      </div>

      <div v-if="!published && scheduledAt" class="flex flex-wrap items-center gap-3 rounded-xl border px-4 py-3 text-sm leading-normal" data-test="scheduled">
        <Clock class="size-4.5 shrink-0" aria-hidden="true" />
        <span class="min-w-60 flex-1">
          <span class="font-semibold">Publishes on {{ formatDateTime(scheduledAt) }}</span><template v-if="check?.publishScheduledByName">, set by {{ check.publishScheduledByName }}</template>.
          It’s checked again then: if anything is missing it stays a draft.
        </span>
        <Button v-if="canPublish" variant="outline" size="sm" :disabled="busy" data-test="cancel-schedule" @click="cancelSchedule">Cancel schedule</Button>
      </div>
      <AppAlert v-if="!published && check?.publishFailedReason" variant="attention" :title="`The scheduled publish didn't happen: ${check.publishFailedReason}`" />
      <div v-else-if="!published && !scheduledAt" class="flex flex-wrap items-center gap-3 rounded-xl border px-4 py-3 text-sm leading-normal">
        <Info class="size-4.5 shrink-0" aria-hidden="true" />
        <span class="min-w-60 flex-1">This plan is a draft. Change anything, prices included, with <span class="font-semibold">Edit</span>. Once published, prices are changed here one at a time.</span>
      </div>

      <div v-if="problemsShown" role="alert" class="flex flex-col gap-2.5 rounded-xl border border-danger px-4 py-3.5" data-test="publish-check">
        <h2 class="m-0 text-[15px] font-semibold">Can’t publish yet</h2>
        <ul class="m-0 flex list-none flex-col gap-2 p-0">
          <li v-for="problem in check!.problems" :key="problem.message" class="flex flex-wrap items-center gap-2.5 text-sm leading-normal">
            <StatusDot tone="danger" />
            <span class="min-w-50 flex-1">{{ problem.message }}</span>
            <Button v-if="canEdit && stepFromCheck[problem.step]" variant="outline" size="sm" as-child>
              <RouterLink :to="{ name: 'plan-edit', params: { id: plan.id }, query: { step: stepFromCheck[problem.step] } }">Fix in {{ problem.step }}</RouterLink>
            </Button>
          </li>
        </ul>
        <div v-if="check!.warnings.length" class="flex flex-col gap-1.5 border-t pt-2.5">
          <span class="text-[13px] font-medium">These don’t stop publishing</span>
          <span v-for="warning in check!.warnings" :key="warning.message" class="flex items-center gap-2.5 text-sm">
            <StatusDot tone="warning" />{{ warning.message }}
          </span>
        </div>
      </div>

      <Card as="article" :aria-label="plan.name" class="flex flex-col gap-6 p-5 md:p-6">
        <FormSection v-for="section in details" :key="section.title" :title="section.title" :description="section.description">
          <dl class="m-0 grid text-sm md:grid-cols-[minmax(140px,200px)_1fr]">
            <template v-for="([label, value], index) in section.rows" :key="label">
              <dt :class="['text-muted-foreground md:py-2.5', index && 'pt-3 md:border-t']">{{ label }}</dt>
              <dd :class="['m-0 leading-normal md:py-2.5', index && 'md:border-t', label === 'Code' && 'tabular-nums']">{{ value }}</dd>
            </template>
          </dl>
        </FormSection>

        <FormSection title="Applications and features" description="What each organization on this plan gets.">
          <EmptyState v-if="!applications.length" title="No applications yet" description="Add them with Edit." />
          <div v-for="application in applications" :key="application.applicationId" class="overflow-clip rounded-xl border" :data-test="`app-${application.name}`">
            <div class="flex items-center gap-2.5 px-4 py-3 text-sm font-semibold">
              {{ application.name }}
              <span class="flex-1" />
              <span class="text-[13px] font-normal text-muted-foreground">{{ application.features.length }} {{ application.features.length === 1 ? 'feature' : 'features' }}</span>
            </div>
            <table class="w-full border-separate border-spacing-0 text-sm">
              <thead>
                <tr class="text-left text-xs text-muted-foreground">
                  <th class="border-t px-4 py-2 font-medium">Feature</th>
                  <th class="border-t px-4 py-2 text-right font-medium">Included</th>
                  <th class="hidden border-t px-4 py-2 font-medium md:table-cell">Extras</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="feature in application.features" :key="feature.applicationFeatureId">
                  <td class="border-t px-4 py-2.5">
                    {{ feature.name }}
                    <LabelCapsule v-if="feature.isMandatory" class="ml-1.5">Always included</LabelCapsule>
                  </td>
                  <td class="border-t px-4 py-2.5 text-right tabular-nums">{{ included(feature) }}</td>
                  <td class="hidden border-t px-4 py-2.5 text-muted-foreground md:table-cell">{{ extrasText(feature) }}</td>
                </tr>
              </tbody>
            </table>
          </div>
        </FormSection>

        <FormSection
          title="Prices"
          :description="published ? 'What each region pays, per gateway. Changes apply to new subscriptions and renewals.' : 'What each region pays, per gateway. Change them with Edit.'"
        >
          <EmptyState v-if="!priceRegions.length" title="No prices yet" :description="published ? 'Add a price so organizations can buy this plan.' : 'Add them with Edit.'" />
          <PlanPriceTable
            v-for="block in priceRegions"
            :key="block.id"
            :region="block.region"
            :prices="block.prices"
            :all-prices="prices.prices"
            :missing="editablePrices ? block.missing : []"
            :extra-features="prices.extraFeatures"
            :interval="plan.interval"
            :published="published"
            :editable="editablePrices"
            :gateway-kinds="gatewayKinds"
            @change="price => priceDialog = { price }"
            @switch-off="price => priceOff = price"
            @switch-on="priceOn"
            @add="gatewayId => priceDialog = { regionId: block.id, gatewayId }"
          />
          <div v-if="editablePrices && regionsWithoutPrices.length">
            <Button variant="outline" data-test="add-region-price" @click="priceDialog = { regionId: regionsWithoutPrices[0]!.id }">
              <Plus />Add a price for another region
            </Button>
          </div>
        </FormSection>

        <FormSection v-if="published || plan.hasSubscriptions" title="Subscribed organizations" description="Organizations whose current subscription is on this plan.">
          <PlanOrganizations :plan-id="plan.id" />
        </FormSection>
      </Card>

      <PriceAmountsDialog
        :open="!!priceDialog"
        :plan-id="plan.id"
        :row-version="plan.rowVersion"
        :info="prices"
        :interval="plan.interval"
        :price="priceDialog?.price ?? null"
        :region-id="priceDialog?.regionId ?? null"
        :gateway-id="priceDialog?.gatewayId ?? null"
        @done="priceSaved"
        @cancel="priceDialog = null"
      />
      <PriceSwitchOffDialog
        :open="!!priceOff"
        :plan-id="plan.id"
        :price-id="priceOff?.id ?? null"
        :label="priceOff ? `${priceOff.regionName} ${priceOff.gatewayName}` : ''"
        :row-version="plan.rowVersion"
        @done="priceOff = null; reload()"
        @cancel="priceOff = null"
      />
      <SchedulePublishDialog
        :open="scheduleOpen"
        :plan-name="plan.name"
        :saving="busy"
        :error="scheduleError"
        @schedule="schedule"
        @cancel="scheduleOpen = false"
      />
      <SwitchPlanOffDialog
        :open="switchOffOpen"
        :plan-id="plan.id"
        :plan-name="plan.name"
        :row-version="plan.rowVersion"
        @done="switchOffOpen = false; reload()"
        @cancel="switchOffOpen = false"
      />
      <ConfirmDialog
        :open="deleteOpen"
        :title="`Delete ${plan.name}?`"
        description="The draft, its applications and its prices are removed for good, and its name and code can be used again. No organization has used it."
        confirm-text="Delete draft"
        danger
        :loading="busy"
        :error="deleteError"
        @confirm="removeDraft"
        @cancel="deleteOpen = false"
      />
    </template>
  </div>
</template>
