<script setup lang="ts">
import type { PlanOption, PlanOptionsPage } from '@/services/organizations'
import type { BillingInterval, SeatBillingModel } from '@/services/plans'
import type { FormErrors, OrganizationForm } from '../../organizationForm'
import { Check, Search } from '@lucide/vue'
import { watchDebounced } from '@vueuse/core'
import { computed, ref, watch } from 'vue'
import DataPagination from '@/components/data/DataPagination.vue'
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

type Choice<T extends string> = { value: T, label: string }
const billing = ref('all')
const users = ref('all')
const trial = ref('all')
const search = ref('')
const page = ref(1)

const filterRows = [
  { label: 'Billing', model: billing, choices: [{ value: 'all', label: 'All' }, { value: 'Monthly', label: 'Monthly' }, { value: 'Yearly', label: 'Yearly' }] as Choice<string>[] },
  { label: 'Users billed', model: users, choices: [{ value: 'all', label: 'All' }, { value: 'SeatBundle', label: 'As a bundle' }, { value: 'PerSeat', label: 'Per seat' }] as Choice<string>[] },
  { label: 'Trial', model: trial, choices: [{ value: 'all', label: 'All' }, { value: 'yes', label: 'With trial' }, { value: 'no', label: 'No trial' }] as Choice<string>[] },
]

const result = ref<PlanOptionsPage | null>(null)
const loading = ref(false)
const loadError = ref<string | null>(null)
const plans = computed(() => result.value?.items ?? [])
const filtered = computed(() => billing.value !== 'all' || users.value !== 'all' || trial.value !== 'all' || !!search.value.trim())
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
      interval: billing.value === 'all' ? null : billing.value as BillingInterval,
      seatBillingModel: users.value === 'all' ? null : users.value as SeatBillingModel,
      hasTrial: trial.value === 'all' ? null : trial.value === 'yes',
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
watch([billing, users, trial], () => {
  page.value === 1 ? void load() : page.value = 1
})
watchDebounced(search, () => {
  page.value === 1 ? void load() : page.value = 1
}, { debounce: 300 })
watch(page, () => void load())
void load()

function clearFilters() {
  billing.value = 'all'
  users.value = 'all'
  trial.value = 'all'
  search.value = ''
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
      <span>Plans on sale in the <span class="font-medium text-foreground">{{ result.region.name }}</span> region, priced in {{ result.region.currency }}, paid by Cash.</span>
    </div>

    <div class="flex flex-col gap-3 rounded-xl border p-3.5 md:flex-row md:flex-wrap md:items-center md:gap-x-6">
      <div class="relative min-w-56 md:flex-1">
        <Search class="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
        <Input v-model="search" class="pl-9" placeholder="Search plans or applications" aria-label="Search plans" data-test="plan-search" />
      </div>
      <div v-for="row in filterRows" :key="row.label" class="flex items-center gap-2" role="radiogroup" :aria-label="row.label">
        <span class="text-xs text-muted-foreground">{{ row.label }}</span>
        <div class="inline-flex rounded-full border p-0.5">
          <button
            v-for="choice in row.choices"
            :key="choice.value"
            type="button"
            role="radio"
            :aria-checked="row.model.value === choice.value"
            :class="['h-7 rounded-full px-3 text-xs whitespace-nowrap', row.model.value === choice.value ? 'bg-foreground text-background' : 'text-muted-foreground hover:text-foreground']"
            :data-test="`filter-${row.label}-${choice.value}`"
            @click="row.model.value = choice.value"
          >
            {{ choice.label }}
          </button>
        </div>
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
      description="Publish a plan with a Cash price in this region, or choose another country."
    />

    <ul v-else id="org-plan" class="m-0 flex list-none flex-col gap-3 p-0" aria-label="Plans">
      <li v-for="plan in plans" :key="plan.id">
        <article
          :class="['flex flex-col gap-4 rounded-xl border p-4 transition-colors md:flex-row md:items-center md:gap-6 md:p-5', form.planId === plan.id ? 'border-foreground ring-1 ring-foreground' : errors['org-plan'] ? 'border-2 border-danger' : 'hover:border-muted-foreground']"
          :data-test="`plan-option-${plan.name}`"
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
            <Button
              :variant="form.planId === plan.id ? 'default' : 'outline'"
              :aria-invalid="errors['org-plan'] ? 'true' : undefined"
              :aria-describedby="errors['org-plan'] ? 'org-plan-error' : undefined"
              :data-test="`choose-${plan.name}`"
              @click="emit('choose', plan)"
            >
              <Check v-if="form.planId === plan.id" aria-hidden="true" />
              {{ form.planId === plan.id ? 'Chosen' : 'Choose' }}
            </Button>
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
