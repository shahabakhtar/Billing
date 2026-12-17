<script setup lang="ts">
import type { PlanOption, PlanOptionsPage } from '@/services/organizations'
import type { BillingInterval, SeatBillingModel } from '@/services/plans'
import type { FormErrors, OrganizationForm } from '../../organizationForm'
import type { FilterOption } from '@/components/data/types'
import { Check, Search } from '@lucide/vue'
import { watchDebounced } from '@vueuse/core'
import { computed, ref, watch } from 'vue'
import DataPagination from '@/components/data/DataPagination.vue'
import FilterSelect from '@/components/data/FilterSelect.vue'
import LabelCapsule from '@/components/display/LabelCapsule.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import Skeleton from '@/components/feedback/Skeleton.vue'
import FieldError from '@/components/form/FieldError.vue'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { pageError } from '@/lib/forms'
import { formatMoney } from '@/lib/format/money'
import { listPlanOptions } from '@/services/organizations'
import { includedText } from '../../organizationForm'

/** The plans on offer in the country's region, 10 a page. Every filter change, search or page change fetches again. */
const props = defineProps<{ errors: FormErrors }>()
const form = defineModel<OrganizationForm>('form', { required: true })
const emit = defineEmits<{ choose: [plan: PlanOption] }>()

const pageSize = 10

const billing = ref<BillingInterval>()
const seatBilling = ref<SeatBillingModel>()
const trial = ref<'yes' | 'no'>()
const search = ref('')
const page = ref(1)

const billingOptions: FilterOption<BillingInterval>[] = [{ value: 'Monthly', label: 'Monthly' }, { value: 'Yearly', label: 'Yearly' }]
const seatBillingOptions: FilterOption<SeatBillingModel>[] = [{ value: 'SeatBundle', label: 'As a bundle' }, { value: 'PerSeat', label: 'Per seat' }]
const trialOptions: FilterOption<'yes' | 'no'>[] = [{ value: 'yes', label: 'With trial' }, { value: 'no', label: 'No trial' }]

const result = ref<PlanOptionsPage | null>(null)
const loading = ref(false)
const loadError = ref<string | null>(null)
const plans = computed(() => result.value?.items ?? [])
const filtered = computed(() => billing.value !== undefined || seatBilling.value !== undefined || trial.value !== undefined || !!search.value.trim())
let requestId = 0

async function load() {
  const current = ++requestId
  loading.value = true
  loadError.value = null
  try {
    const answer = await listPlanOptions(form.value.countryCode, {
      page: page.value,
      size: pageSize,
      search: search.value,
      interval: billing.value ?? null,
      seatBillingModel: seatBilling.value ?? null,
      hasTrial: trial.value === undefined ? null : trial.value === 'yes',
    })
    if (current === requestId) result.value = answer
  }
  catch (failure) {
    if (current === requestId)
      loadError.value = pageError(failure, 'Couldn\'t load the plans. Please try again.') ?? 'Couldn\'t load the plans. Please try again.'
  }
  finally {
    if (current === requestId) loading.value = false
  }
}

// A filter change starts again at page 1; typing waits for a pause first.
watch([billing, seatBilling, trial], () => {
  page.value === 1 ? void load() : page.value = 1
})
watchDebounced(search, () => {
  page.value === 1 ? void load() : page.value = 1
}, { debounce: 300 })
watch(page, () => void load())
void load()

function clearFilters() {
  billing.value = undefined
  seatBilling.value = undefined
  trial.value = undefined
  search.value = ''
}

function select(plan: PlanOption) {
  if (form.value.planId === plan.id) return
  emit('choose', plan)
}

// The headline features of each application: users first, then a couple more.
function highlights(plan: PlanOption) {
  return plan.applications.map(application => ({
    name: application.name,
    features: [...application.features].sort((a, b) => Number(b.kind === 'Quota') - Number(a.kind === 'Quota')).slice(0, 3).map(includedText),
  }))
}
</script>

<template>
  <div class="flex flex-col gap-5">
    <div v-if="result" class="flex flex-wrap items-center gap-x-4 gap-y-1 text-[13px] text-muted-foreground" data-test="plan-region">
      <span>Plans on sale in the <span class="font-medium text-foreground">{{ result.region.name }}</span> region, priced in {{ result.region.currency }}. </span>
    </div>

    <div class="flex flex-col gap-3 rounded-xl border p-3.5 md:flex-row md:flex-wrap md:items-center md:gap-x-6">
      <div class="relative min-w-56 md:flex-1">
        <Search class="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
        <Input v-model="search" class="pl-9" placeholder="Search plans or applications" aria-label="Search plans" data-test="plan-search" />
      </div>
      <div class="flex flex-wrap items-center gap-2">
        <FilterSelect v-model="billing" label="Billing" :options="billingOptions" data-test="filter-Billing" />
        <FilterSelect v-model="seatBilling" label="Users billed" :options="seatBillingOptions" data-test="filter-Users billed" />
        <FilterSelect v-model="trial" label="Trial" :options="trialOptions" data-test="filter-Trial" />
      </div>
    </div>

    <FieldError v-if="errors['org-plan']" id="org-plan-error" role="alert">{{ errors['org-plan'] }}</FieldError>

    <div v-if="loading" class="flex flex-col gap-3" role="status" aria-label="Loading plans">
      <Skeleton v-for="item in 3" :key="item" class="h-28 w-full rounded-xl" />
    </div>
    <AppAlert v-else-if="loadError" variant="danger" :title="loadError">
      <template #action>
        <Button variant="outline" size="sm" @click="load">Try again</Button>
      </template>
    </AppAlert>
    <EmptyState v-else-if="!plans.length && filtered" title="No plan matches these filters" description="Search looks at plan and application names.">
      <Button variant="outline" @click="clearFilters">Clear filters</Button>
    </EmptyState>
    <EmptyState
      v-else-if="!plans.length"
      title="No plan is on sale in this region"
      description="Publish a plan with a price in this region, or choose another country."
    />

    <ul v-else id="org-plan" class="m-0 flex list-none flex-col gap-3 p-0" aria-label="Plans">
      <li v-for="plan in plans" :key="plan.id">
        <article
          role="button"
          tabindex="0"
          :aria-pressed="form.planId === plan.id"
          :aria-invalid="errors['org-plan'] ? 'true' : undefined"
          :aria-describedby="errors['org-plan'] ? 'org-plan-error' : undefined"
          :class="['flex cursor-pointer flex-col gap-4 rounded-xl border p-4 transition-colors md:flex-row md:items-center md:gap-6 md:p-5', form.planId === plan.id ? 'border-foreground ring-1 ring-foreground' : errors['org-plan'] ? 'border-2 border-danger' : 'hover:border-muted-foreground']"
          :data-test="`plan-option-${plan.name}`"
          @click="select(plan)"
          @keydown.enter.prevent="select(plan)"
          @keydown.space.prevent="select(plan)"
        >
          <div class="flex min-w-0 flex-1 flex-col gap-2.5">
            <div class="flex flex-wrap items-center gap-2">
              <h3 class="m-0 text-base font-semibold">{{ plan.name }}</h3>
              <LabelCapsule v-if="plan.isUnrestricted">Internal</LabelCapsule>
              <span v-else-if="!plan.isPublic" class="inline-flex h-6 items-center rounded-full border px-2.5 text-xs">Admins only</span>
            </div>
            <p v-if="plan.description" class="m-0 line-clamp-2 text-[13px] text-muted-foreground">{{ plan.description }}</p>
            <div class="flex flex-wrap gap-x-4 gap-y-1 text-[13px] text-muted-foreground">
              <span>{{ plan.interval === 'Monthly' ? 'Monthly' : 'Yearly' }}</span>
              <span>Users {{ plan.seatBillingModel === 'PerSeat' ? 'billed per seat' : 'billed as a bundle' }}</span>
              <span>{{ plan.trialDays ? `${plan.trialDays}-day trial` : 'No trial' }}</span>
              <span v-if="plan.gatewayName" class="font-medium text-foreground">{{ plan.isCash ? 'Cash payment' : plan.gatewayName }}</span>
            </div>
            <div class="flex flex-wrap gap-2">
              <span v-for="application in highlights(plan)" :key="application.name" class="inline-flex flex-wrap items-center gap-x-1.5 rounded-lg bg-muted px-2.5 py-1 text-xs">
                <span class="font-medium">{{ application.name }}</span>
                <span class="text-muted-foreground">{{ application.features.join(' · ') }}</span>
              </span>
            </div>
          </div>
          <div class="flex items-center justify-between gap-4 md:flex-col md:items-end md:justify-center">
            <span class="flex flex-col md:items-end">
              <span class="text-lg font-semibold tabular-nums">{{ plan.amount ? formatMoney(plan.amount, plan.currency) : 'Free' }}</span>
              <span class="text-xs text-muted-foreground">{{ plan.interval === 'Monthly' ? 'a month' : 'a year' }}</span>
            </span>
            <span v-if="form.planId === plan.id" class="inline-flex items-center gap-1.5 text-sm font-medium" :data-test="`chosen-${plan.name}`">
              <Check class="size-4" aria-hidden="true" />
              Chosen
            </span>
          </div>
        </article>
      </li>
    </ul>

    <DataPagination
      v-if="result && !loadError && result.totalPages > 1"
      v-model:page="page"
      :total-pages="result.totalPages"
      :total-items="result.totalItems"
      :page-count="plans.length"
      :size="pageSize"
      :sizes="[pageSize]"
      :noun="['plan', 'plans']"
      data-test="plan-pages"
    />
  </div>
</template>
