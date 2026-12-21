<script setup lang="ts">
import type { ListFilter } from '@/components/data/types'
import type { Plan, PlanListState } from '@/services/plans'
import { Clock, Ellipsis, Plus } from '@lucide/vue'
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { toast } from 'vue-sonner'
import { tableColumns } from '@/components/data/columns'
import ListTable from '@/components/data/ListTable.vue'
import LabelCapsule from '@/components/display/LabelCapsule.vue'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import ConfirmDialog from '@/components/feedback/ConfirmDialog.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { formatDateTime } from '@/lib/date'
import { pageError } from '@/lib/forms'
import { Permissions } from '@/lib/permissions'
import { deletePlan, listPlans, switchPlanOn } from '@/services/plans'
import { useAuthStore } from '@/stores/auth'
import SwitchPlanOffDialog from '../components/dialogs/SwitchPlanOffDialog.vue'
import { audienceOptions, intervalOptions, saleOptions, statusOptions } from '../planOptions'

const auth = useAuthStore()
const canCreate = computed(() => auth.can(Permissions.PlansCreate))
const canPublish = computed(() => auth.can(Permissions.PlansPublish))
const canEdit = computed(() => auth.can(Permissions.PlansUpdate))
const canDelete = computed(() => auth.can(Permissions.PlansDelete))

const filters: ListFilter[] = [
  { key: 'status', label: 'Status', options: statusOptions, multiple: true },
  { key: 'sale', label: 'Sale', options: saleOptions, multiple: true },
  { key: 'interval', label: 'Interval', options: intervalOptions, multiple: true },
  { key: 'audience', label: 'Who can choose it', options: audienceOptions, multiple: true },
]

function toRow(plan: Plan) {
  return {
    ...plan,
    isDraft: plan.currentVersion.status === 'Draft',
    trial: plan.currentVersion.trialDays ? `${plan.currentVersion.trialDays} days` : 'None',
    audience: plan.isPublic ? 'Customers and admins' : 'Admins only',
    scheduledAt: plan.currentVersion.publishScheduledAt ? formatDateTime(plan.currentVersion.publishScheduledAt) : '',
  }
}

async function fetchRows(state: PlanListState) {
  const page = await listPlans(state)
  return { ...page, items: page.items.map(toRow) }
}

const { TableColumn, TableActions } = tableColumns<ReturnType<typeof toRow>>()
const table = ref<{ reload: () => Promise<void> } | null>(null)
const reload = () => table.value?.reload()

const offFor = ref<Plan | null>(null)

async function turnOn(plan: Plan) {
  try {
    await switchPlanOn(plan.id)
    toast.success(`${plan.name} is on sale again`)
    await reload()
  }
  catch (failure) {
    const message = pageError(failure, 'Couldn\'t switch the plan on. Please try again.')
    if (message) toast.error(message)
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
    await reload()
  }
  catch (failure) {
    deleteError.value = pageError(failure, 'Couldn\'t delete the plan. Please try again.')
  }
  finally {
    deleting.value = false
  }
}

function switchedOff() {
  offFor.value = null
  reload()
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

  <ListTable
    ref="table"
    label="Plans"
    :noun="['plan', 'plans']"
    :fetch="fetchRows"
    :filters="filters"
    default-sort="created"
    storage-key="plans"
    search-placeholder="Search name or code"
  >
    <TableColumn field="name" label="Plan" sortable>
      <template #default="{ row }">
        <span class="flex flex-col gap-0.5">
          <RouterLink :to="{ name: 'plan', params: { id: row.id } }" class="font-medium hover:underline" :data-test="`plan-${row.code}`">{{ row.name }}</RouterLink>
          <span class="flex items-center gap-2">
            <span class="text-xs tracking-[0.02em] text-muted-foreground tabular-nums">{{ row.code }}</span>
            <LabelCapsule v-if="row.isUnrestricted" :data-test="`internal-${row.code}`">Internal</LabelCapsule>
          </span>
        </span>
      </template>
    </TableColumn>
    <TableColumn field="interval" label="Interval" />
    <TableColumn field="status" label="Status">
      <template #default="{ row }">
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
    </TableColumn>
    <TableColumn field="sale" label="Sale">
      <template #default="{ row }">
        <span v-if="row.isDraft" class="text-[13px] text-muted-foreground">Not on sale</span>
        <StatusCapsule v-else :on="row.isActive">{{ row.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
      </template>
    </TableColumn>
    <TableColumn field="audience" label="Who can choose it" />
    <TableColumn field="trial" label="Trial" align="right" class="tabular-nums" />
    <TableColumn field="applications" label="Applications" class="whitespace-normal">
      <template #default="{ row }">
        <div v-if="row.currentVersion.applicationNames.length" class="flex max-w-[260px] flex-wrap gap-1.5">
          <span
            v-for="name in row.currentVersion.applicationNames"
            :key="name"
            class="inline-flex h-6 items-center rounded-md border border-line px-2 text-xs whitespace-nowrap"
          >{{ name }}</span>
        </div>
        <span v-else class="text-[13px] text-muted-foreground">None yet</span>
      </template>
    </TableColumn>
    <TableColumn field="currentVersion.activePriceCount" label="Prices" align="right" class="tabular-nums" />
    <TableColumn field="currentSubscriptionCount" label="Subscriptions" align="right" class="tabular-nums" />
    <TableActions>
      <template #default="{ row }">
        <DropdownMenu>
          <DropdownMenuTrigger as-child>
            <Button variant="ghost" size="icon-sm" :aria-label="`Actions for ${row.name}`" :data-test="`actions-${row.code}`">
              <Ellipsis />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" class="min-w-[220px]">
            <DropdownMenuItem as-child>
              <RouterLink :to="{ name: 'plan', params: { id: row.id } }">Open plan</RouterLink>
            </DropdownMenuItem>
            <DropdownMenuItem v-if="canEdit && !row.isUnrestricted" as-child>
              <RouterLink :to="{ name: 'plan-edit', params: { id: row.id } }" :data-test="`edit-${row.code}`">Edit plan</RouterLink>
            </DropdownMenuItem>
            <DropdownMenuItem v-if="row.isDraft && canPublish" as-child>
              <RouterLink :to="{ name: 'plan', params: { id: row.id } }">Publish or schedule</RouterLink>
            </DropdownMenuItem>
            <template v-if="row.isDraft && canDelete && !row.currentSubscriptionCount">
              <DropdownMenuSeparator />
              <DropdownMenuItem variant="destructive" :data-test="`delete-${row.code}`" @select="deleteError = null; deleteFor = row">Delete draft</DropdownMenuItem>
            </template>
            <template v-if="!row.isDraft && canPublish && !row.isUnrestricted">
              <DropdownMenuSeparator />
              <DropdownMenuItem v-if="row.isActive" :data-test="`switch-off-${row.code}`" @select="offFor = row">Switch off</DropdownMenuItem>
              <DropdownMenuItem v-else :data-test="`switch-on-${row.code}`" @select="turnOn(row)">Switch on</DropdownMenuItem>
            </template>
          </DropdownMenuContent>
        </DropdownMenu>
      </template>
    </TableActions>

    <template #mobile="{ row }">
      <div class="flex flex-col gap-2">
        <div class="flex flex-wrap items-center gap-2">
          <RouterLink :to="{ name: 'plan', params: { id: row.id } }" class="flex-1 font-medium">{{ row.name }}</RouterLink>
          <LabelCapsule v-if="row.isUnrestricted">Internal</LabelCapsule>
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

    <template #empty="{ filtered, clearFilters }">
      <EmptyState v-if="filtered" title="No plan matches these filters" description="Search looks at plan names and codes.">
        <Button variant="outline" @click="clearFilters">Clear filters</Button>
      </EmptyState>
      <EmptyState v-else title="No plans yet" description="Create a plan, add its applications and prices, then publish it." />
    </template>
  </ListTable>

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
