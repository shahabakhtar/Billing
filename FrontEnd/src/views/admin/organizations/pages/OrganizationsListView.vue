<script setup lang="ts">
import type { ListFilter } from '@/components/data/types'
import type { OrganizationListItem, OrganizationListState } from '@/services/organizations'
import { Ellipsis, Plus } from '@lucide/vue'
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { tableColumns } from '@/components/data/columns'
import ListTable from '@/components/data/ListTable.vue'
import TableActions from '@/components/data/TableActions.vue'
import LabelCapsule from '@/components/display/LabelCapsule.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { formatDate } from '@/lib/date'
import { Permissions } from '@/lib/permissions'
import { listOrganizations } from '@/services/organizations'
import { listPlans } from '@/services/plans'
import { lookupRegions } from '@/services/regions'
import { useAuthStore } from '@/stores/auth'
import { formatDay, subscriptionStatus, subscriptionStatusOptions } from '../organizationOptions'

const auth = useAuthStore()
const canCreate = computed(() => auth.can(Permissions.OrganizationsCreate))

const planOptions = ref<{ value: string, label: string }[]>([])
const regionOptions = ref<{ value: string, label: string }[]>([])

// The plan filter needs the plans list, so only admins who may read plans get it.
if (auth.can(Permissions.PlansRead)) {
  listPlans({ search: '', filters: { status: ['Published'], sale: [], interval: [], audience: [] }, sort: 'name', dir: 'asc', page: 1, size: 100 })
    .then(page => planOptions.value = page.items.map(plan => ({ value: plan.id, label: plan.name })))
    .catch(() => {})
}
lookupRegions()
  .then(page => regionOptions.value = page.items.map(region => ({ value: region.id, label: region.name })))
  .catch(() => {})

const filters = computed<ListFilter[]>(() => [
  { key: 'status', label: 'Status', options: subscriptionStatusOptions, multiple: true },
  ...(planOptions.value.length ? [{ key: 'planId', label: 'Plan', options: planOptions.value, multiple: true }] : []),
  ...(regionOptions.value.length ? [{ key: 'regionId', label: 'Region', options: regionOptions.value, multiple: true }] : []),
])

function toRow(organization: OrganizationListItem) {
  const subscription = organization.subscription
  return {
    ...organization,
    plan: subscription?.planName ?? '',
    status: subscription ? subscriptionStatus(subscription.status) : null,
    next: nextText(organization),
  }
}

function nextText(organization: OrganizationListItem) {
  const subscription = organization.subscription
  if (!subscription) return ''
  if (subscription.status === 'Trialing' && subscription.trialEndsAt) return `Trial ends ${formatDay(subscription.trialEndsAt)}`
  if (!subscription.nextDate) return ''
  return subscription.status === 'Active' ? `Renews ${formatDay(subscription.nextDate)}` : `Due ${formatDay(subscription.nextDate)}`
}

async function fetchRows(state: OrganizationListState) {
  const page = await listOrganizations(state)
  return { ...page, items: page.items.map(toRow) }
}

const { TableColumn } = tableColumns<ReturnType<typeof toRow>>()
</script>

<template>
  <PageHeader
    title="Organizations"
    description="The customers who subscribe to our applications: their plan, subscription and invoices."
  >
    <template v-if="canCreate" #actions>
      <Button as-child>
        <RouterLink :to="{ name: 'organization-create' }" data-test="create-organization">
          <Plus aria-hidden="true" />
          Create organization
        </RouterLink>
      </Button>
    </template>
  </PageHeader>

  <ListTable
    label="Organizations"
    :noun="['organization', 'organizations']"
    :fetch="fetchRows"
    :filters="filters"
    default-sort="created"
    storage-key="organizations"
    search-placeholder="Search name, slug or owner email"
  >
    <TableColumn field="name" label="Organization" sortable>
      <template #default="{ row }">
        <span class="flex flex-col gap-0.5">
          <RouterLink :to="{ name: 'organization', params: { id: row.id } }" class="font-medium hover:underline" :data-test="`organization-${row.slug}`">{{ row.name }}</RouterLink>
          <span class="text-xs text-muted-foreground">{{ row.slug }}</span>
        </span>
      </template>
    </TableColumn>
    <TableColumn field="owner" label="Owner">
      <template #default="{ row }">
        <span v-if="row.ownerEmail" class="flex flex-col gap-0.5">
          <span>{{ row.ownerName }}</span>
          <span class="text-xs text-muted-foreground">{{ row.ownerEmail }}</span>
        </span>
        <span v-else class="text-muted-foreground">—</span>
      </template>
    </TableColumn>
    <TableColumn field="countryName" label="Country" />
    <TableColumn field="plan" label="Plan">
      <template #default="{ row }">
        <span v-if="row.subscription" class="flex flex-wrap items-center gap-2">
          {{ row.subscription.planName }}
          <LabelCapsule v-if="row.subscription.isUnrestricted">Internal</LabelCapsule>
        </span>
        <span v-else class="text-muted-foreground">No plan</span>
      </template>
    </TableColumn>
    <TableColumn field="status" label="Subscription">
      <template #default="{ row }">
        <span v-if="row.status" class="inline-flex items-center gap-2" :data-test="`status-${row.slug}`">
          <StatusDot :tone="row.status.tone" />{{ row.status.label }}
        </span>
        <span v-else class="text-muted-foreground">—</span>
      </template>
    </TableColumn>
    <TableColumn field="next" label="Next" class="tabular-nums" />
    <TableColumn field="createdAt" label="Created" sortable align="right" class="tabular-nums">
      <template #default="{ row }">{{ formatDate(row.createdAt) }}</template>
    </TableColumn>

    <TableActions>
      <template #default="{ row }">
        <DropdownMenu>
          <DropdownMenuTrigger as-child>
            <Button variant="ghost" size="icon-sm" :aria-label="`Actions for ${row.name}`" :data-test="`actions-${row.slug}`">
              <Ellipsis />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" class="min-w-[220px]">
            <DropdownMenuItem as-child>
              <RouterLink :to="{ name: 'organization', params: { id: row.id } }" :data-test="`view-${row.slug}`">View organization</RouterLink>
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
      </template>
    </TableActions>

    <template #mobile="{ row }">
      <div class="flex flex-col gap-2">
        <div class="flex flex-wrap items-center gap-2">
          <RouterLink :to="{ name: 'organization', params: { id: row.id } }" class="flex-1 font-medium">{{ row.name }}</RouterLink>
          <span v-if="row.status" class="inline-flex items-center gap-2 text-[13px]"><StatusDot :tone="row.status.tone" />{{ row.status.label }}</span>
        </div>
        <div class="flex flex-wrap gap-3 text-[13px] text-muted-foreground">
          <span>{{ row.plan || 'No plan' }}</span>
          <span>{{ row.countryName }}</span>
          <span v-if="row.ownerEmail">{{ row.ownerEmail }}</span>
          <span v-if="row.next">{{ row.next }}</span>
        </div>
      </div>
    </template>

    <template #empty="{ filtered, clearFilters }">
      <EmptyState v-if="filtered" title="No organization matches these filters" description="Search looks at names, slugs and owner emails.">
        <Button variant="outline" @click="clearFilters">Clear filters</Button>
      </EmptyState>
      <EmptyState v-else title="No organizations yet" description="Create an organization and give it a plan. Its owner gets a welcome email with the first invoice.">
        <Button v-if="canCreate" as-child>
          <RouterLink :to="{ name: 'organization-create' }">Create organization</RouterLink>
        </Button>
      </EmptyState>
    </template>
  </ListTable>
</template>
