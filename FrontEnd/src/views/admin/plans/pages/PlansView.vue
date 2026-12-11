<script setup lang="ts">
import type { DataColumn } from '@/components/data/columns'
import type { Plan, PlanSort } from '@/services/plans'
import { Clock, Ellipsis, Plus, RefreshCw } from '@lucide/vue'
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { toast } from 'vue-sonner'
import { ApiError } from '@/api/errors'
import DataPagination from '@/components/data/DataPagination.vue'
import DataTable from '@/components/data/DataTable.vue'
import MultiFilterSelect from '@/components/data/MultiFilterSelect.vue'
import SearchInput from '@/components/data/SearchInput.vue'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import ConfirmDialog from '@/components/feedback/ConfirmDialog.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { useListPage } from '@/composables/useListPage'
import { formatDateTime } from '@/lib/date'
import { Permissions } from '@/lib/permissions'
import { deletePlan, listPlans, switchPlanOn } from '@/services/plans'
import { useAuthStore } from '@/stores/auth'
import SwitchPlanOffDialog from '../components/SwitchPlanOffDialog.vue'
import { audienceOptions, intervalOptions, pageSizes, planListQuery, saleOptions, statusOptions } from '../listQuery'

const auth = useAuthStore()
const canCreate = computed(() => auth.can(Permissions.PlansCreate))
const canPublish = computed(() => auth.can(Permissions.PlansPublish))
const canDelete = computed(() => auth.can(Permissions.PlansDelete))

const list = useListPage(planListQuery, listPlans)
const { state, searchText, items, totalItems, totalPages, hasFilters, loading, loaded, error } = list

function filterModel<K extends 'status' | 'sale' | 'interval' | 'audience'>(key: K) {
  return computed({
    get: () => state.value.filters[key],
    set: value => list.setFilter(key, value),
  })
}
const statusFilter = filterModel('status')
const saleFilter = filterModel('sale')
const intervalFilter = filterModel('interval')
const audienceFilter = filterModel('audience')

const columns: DataColumn<PlanSort>[] = [
  { key: 'name', label: 'Plan', sort: 'name' },
  { key: 'interval', label: 'Interval' },
  { key: 'status', label: 'Status' },
  { key: 'sale', label: 'Sale' },
  { key: 'audience', label: 'Who can choose it' },
  { key: 'trial', label: 'Trial', align: 'right', class: 'tabular-nums' },
  { key: 'applications', label: 'Applications', class: 'whitespace-normal' },
  { key: 'prices', label: 'Prices', align: 'right', class: 'tabular-nums' },
  { key: 'subscriptions', label: 'Subscriptions', align: 'right', class: 'tabular-nums' },
  { key: 'actions', label: 'Actions', align: 'right', class: 'w-12', srOnly: true },
]

const rows = computed(() => items.value.map(plan => ({
  ...plan,
  isDraft: plan.currentVersion.status === 'Draft',
  trial: plan.currentVersion.trialDays ? `${plan.currentVersion.trialDays} days` : 'None',
  audience: plan.isPublic ? 'Customers and admins' : 'Admins only',
  scheduledAt: plan.currentVersion.publishScheduledAt ? formatDateTime(plan.currentVersion.publishScheduledAt) : '',
})))

const offFor = ref<Plan | null>(null)

async function turnOn(plan: Plan) {
  try {
    await switchPlanOn(plan.id)
    toast.success(`${plan.name} is on sale again`)
    await list.reload()
  }
  catch (failure) {
    toast.error(failure instanceof ApiError ? failure.message : 'Couldn\'t switch the plan on. Please try again.')
  }
}

const deleteFor = ref<Plan | null>(null)
const deleting = ref(false)
const deleteError = ref<string | null>(null)

async function removeDraft() {
  const plan = deleteFor.value
  if (!plan) return
  deleting.value = true
  deleteError.value = null
  try {
    await deletePlan(plan.id)
    toast.success(`${plan.name} deleted`)
    deleteFor.value = null
    await list.reload()
  }
  catch (failure) {
    deleteError.value = failure instanceof ApiError ? failure.message : 'Couldn\'t delete the plan. Please try again.'
  }
  finally {
    deleting.value = false
  }
}

function switchedOff() {
  offFor.value = null
  list.reload()
}
</script>

<template>
  <PageHeader
    title="Plans"
    description="What organizations subscribe to: the applications and features included, and a price for each region and gateway. A plan is a draft until you publish it."
  >
    <template v-if="canCreate" #actions>
      <Button as-child>
        <RouterLink :to="{ name: 'plan-create' }" data-test="create-plan">
          <Plus aria-hidden="true" />
          Create plan
        </RouterLink>
      </Button>
    </template>
  </PageHeader>

  <Card aria-label="Plans list">
    <div class="flex flex-wrap items-center gap-2 border-b border-line-soft px-4 py-3">
      <SearchInput v-model="searchText" label="Search plans" placeholder="Search name or code" data-test="search" />
      <MultiFilterSelect v-model="statusFilter" label="Status" :options="statusOptions" data-test="status-filter" />
      <MultiFilterSelect v-model="saleFilter" label="Sale" :options="saleOptions" data-test="sale-filter" />
      <MultiFilterSelect v-model="intervalFilter" label="Interval" :options="intervalOptions" data-test="interval-filter" />
      <MultiFilterSelect v-model="audienceFilter" label="Who can choose it" :options="audienceOptions" data-test="audience-filter" />
      <button
        v-if="hasFilters"
        type="button"
        class="h-9 px-1.5 text-[13px] font-medium text-muted-foreground underline underline-offset-3 hover:text-foreground"
        @click="list.clearFilters"
      >
        Clear filters
      </button>
    </div>

    <AppAlert v-if="error" variant="danger" :title="`Couldn't load plans. ${error}`" class="m-4">
      <template #action>
        <Tooltip>
          <TooltipTrigger as-child>
            <Button variant="ghost" size="icon-xs" aria-label="Try again" @click="list.reload">
              <RefreshCw />
            </Button>
          </TooltipTrigger>
          <TooltipContent>Try again</TooltipContent>
        </Tooltip>
      </template>
    </AppAlert>

    <DataTable
      label="Plans"
      :columns="columns"
      :rows="rows"
      :loading="loading"
      :loaded="loaded"
      :sort="state.sort"
      :dir="state.dir"
      @sort="list.sortBy"
    >
      <template #cell-name="{ row }">
        <span class="flex flex-col gap-0.5">
          <RouterLink :to="{ name: 'plan', params: { id: row.id } }" class="font-medium hover:underline" :data-test="`plan-${row.code}`">{{ row.name }}</RouterLink>
          <span class="text-xs tracking-[0.02em] text-muted-foreground tabular-nums">{{ row.code }}</span>
        </span>
      </template>
      <template #cell-status="{ row }">
        <span class="flex flex-col gap-1">
          <span class="inline-flex items-center gap-2">
            <StatusDot :tone="row.isDraft ? 'neutral' : 'success'" />
            {{ row.isDraft ? 'Draft' : 'Published' }}
          </span>
          <span v-if="row.scheduledAt" class="inline-flex items-center gap-1.5 text-xs text-muted-foreground" data-test="scheduled">
            <Clock class="size-3.5" aria-hidden="true" />
            Publishes {{ row.scheduledAt }}
          </span>
        </span>
      </template>
      <template #cell-sale="{ row }">
        <span v-if="row.isDraft" class="text-[13px] text-muted-foreground">Not on sale</span>
        <StatusCapsule v-else :on="row.isActive">{{ row.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
      </template>
      <template #cell-applications="{ row }">
        <div v-if="row.currentVersion.applicationNames.length" class="flex max-w-[260px] flex-wrap gap-1.5">
          <span
            v-for="name in row.currentVersion.applicationNames"
            :key="name"
            class="inline-flex h-6 items-center rounded-md border border-line px-2 text-xs whitespace-nowrap"
          >{{ name }}</span>
        </div>
        <span v-else class="text-[13px] text-muted-foreground">None yet</span>
      </template>
      <template #cell-prices="{ row }">{{ row.currentVersion.activePriceCount }}</template>
      <template #cell-subscriptions="{ row }">{{ row.currentSubscriptionCount }}</template>
      <template #cell-actions="{ row }">
        <DropdownMenu>
          <DropdownMenuTrigger as-child>
            <Button variant="ghost" size="icon-sm" :aria-label="`Actions for ${row.name}`" :data-test="`actions-${row.code}`">
              <Ellipsis />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" class="w-[220px]">
            <DropdownMenuItem as-child>
              <RouterLink :to="{ name: 'plan', params: { id: row.id } }">{{ row.isDraft ? 'Edit plan' : 'Open plan' }}</RouterLink>
            </DropdownMenuItem>
            <DropdownMenuItem v-if="row.isDraft && canPublish" as-child>
              <RouterLink :to="{ name: 'plan', params: { id: row.id }, query: { step: 'prices' } }">Publish or schedule</RouterLink>
            </DropdownMenuItem>
            <template v-if="row.isDraft && canDelete && !row.currentSubscriptionCount">
              <DropdownMenuSeparator />
              <DropdownMenuItem variant="destructive" :data-test="`delete-${row.code}`" @select="deleteError = null; deleteFor = row">Delete draft</DropdownMenuItem>
            </template>
            <template v-if="!row.isDraft && canPublish">
              <DropdownMenuSeparator />
              <DropdownMenuItem v-if="row.isActive" :data-test="`switch-off-${row.code}`" @select="offFor = row">Switch off</DropdownMenuItem>
              <DropdownMenuItem v-else :data-test="`switch-on-${row.code}`" @select="turnOn(row)">Switch on</DropdownMenuItem>
            </template>
          </DropdownMenuContent>
        </DropdownMenu>
      </template>

      <template #mobile="{ row }">
        <div class="flex flex-col gap-2">
          <div class="flex flex-wrap items-center gap-2">
            <RouterLink :to="{ name: 'plan', params: { id: row.id } }" class="flex-1 font-medium">{{ row.name }}</RouterLink>
            <StatusCapsule v-if="!row.isDraft" :on="row.isActive">{{ row.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
          </div>
          <div class="flex flex-wrap gap-3 text-[13px] text-muted-foreground">
            <span class="inline-flex items-center gap-2"><StatusDot :tone="row.isDraft ? 'neutral' : 'success'" />{{ row.isDraft ? 'Draft' : 'Published' }}</span>
            <span>{{ row.interval }}</span>
            <span>{{ row.audience }}</span>
            <span class="tabular-nums">{{ row.currentSubscriptionCount }} subscriptions</span>
          </div>
          <span v-if="row.scheduledAt" class="text-xs text-muted-foreground">Publishes {{ row.scheduledAt }}</span>
          <div v-if="row.currentVersion.applicationNames.length" class="flex flex-wrap gap-1.5">
            <span v-for="name in row.currentVersion.applicationNames" :key="name" class="inline-flex h-6 items-center rounded-md border border-line px-2 text-xs">{{ name }}</span>
          </div>
        </div>
      </template>

      <template #empty>
        <template v-if="!error">
          <EmptyState v-if="hasFilters" title="No plan matches these filters" description="Search looks at plan names and codes.">
            <Button variant="outline" @click="list.clearFilters">Clear filters</Button>
          </EmptyState>
          <EmptyState v-else title="No plans yet" description="Create a plan, add its applications and prices, then publish it." />
        </template>
      </template>
    </DataTable>

    <DataPagination
      v-if="loaded && totalItems > 0"
      :page="state.page"
      :total-pages="totalPages"
      :total-items="totalItems"
      :page-count="items.length"
      :size="state.size"
      :sizes="pageSizes"
      :noun="['plan', 'plans']"
      @update:page="page => list.update({ page })"
      @update:size="size => list.update({ size })"
    />
  </Card>

  <SwitchPlanOffDialog
    :open="!!offFor"
    :plan-id="offFor?.id ?? null"
    :plan-name="offFor?.name ?? ''"
    @done="switchedOff"
    @cancel="offFor = null"
  />
  <ConfirmDialog
    :open="!!deleteFor"
    :title="`Delete ${deleteFor?.name ?? 'this draft'}?`"
    description="The draft, its applications and its prices are removed for good, and its name and code can be used again."
    confirm-text="Delete draft"
    danger
    :loading="deleting"
    :error="deleteError"
    @confirm="removeDraft"
    @cancel="deleteFor = null"
  />
</template>
