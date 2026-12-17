<script setup lang="ts">
import type { StatusTone } from '@/components/display/status'
import type { PlanOrganization, SubscriptionStatus } from '@/services/plans'
import { RefreshCw } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import DataPagination from '@/components/data/DataPagination.vue'
import { tableColumns } from '@/components/data/columns'
import DataTable from '@/components/data/DataTable.vue'
import SearchInput from '@/components/data/SearchInput.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import { Button } from '@/components/ui/button'
import { RouterLink } from 'vue-router'
import { formatDate } from '@/lib/date'
import { pageError } from '@/lib/forms'
import { listPlanOrganizations } from '@/services/plans'

/** The organizations whose current subscription is on the plan: searchable and paged, newest first. */
const props = defineProps<{ planId: string }>()

const pageSizes = [10, 25, 50] as const
const search = ref('')
const query = ref('')
const page = ref(1)
const size = ref<number>(10)
const items = ref<PlanOrganization[]>([])
const totalItems = ref(0)
const totalPages = ref(0)
const loading = ref(false)
const loaded = ref(false)
const error = ref<string | null>(null)
let request = 0

async function load() {
  const mine = ++request
  loading.value = true
  error.value = null
  try {
    const result = await listPlanOrganizations(props.planId, { search: query.value, page: page.value, size: size.value })
    if (mine !== request) return
    items.value = result.items
    totalItems.value = result.totalItems
    totalPages.value = result.totalPages
    loaded.value = true
  }
  catch (failure) {
    if (mine === request) error.value = pageError(failure, 'Please try again.') ?? 'Please try again.'
  }
  finally {
    if (mine === request) loading.value = false
  }
}

let timer: ReturnType<typeof setTimeout> | undefined
watch(search, (value) => {
  clearTimeout(timer)
  timer = setTimeout(() => {
    query.value = value
    page.value = 1
  }, 300)
})
watch([query, page, size, () => props.planId], load, { immediate: true })

const statusText: Record<SubscriptionStatus, [string, StatusTone]> = {
  Trialing: ['Trial', 'info'],
  Pending: ['Pending payment', 'danger'],
  Active: ['Active', 'success'],
  Grace: ['In grace period', 'warning'],
  Unpaid: ['Unpaid', 'danger'],
  Cancelled: ['Cancelled', 'neutral'],
}

const rows = computed(() => items.value.map(row => ({
  ...row,
  id: row.subscriptionId,
  statusLabel: statusText[row.status]?.[0] ?? row.status,
  tone: statusText[row.status]?.[1] ?? 'neutral',
  period: row.status === 'Trialing' && row.trialEndsAt
    ? `Trial ends ${formatDate(row.trialEndsAt)}`
    : `${formatDate(row.currentPeriodStart)} – ${formatDate(row.currentPeriodEnd)}`,
  started: formatDate(row.startedAt),
})))

const { TableColumn } = tableColumns<(typeof rows.value)[number]>()
</script>

<template>
  <div class="flex flex-col gap-3">
    <div class="flex flex-wrap items-center gap-2">
      <SearchInput v-model="search" label="Search organizations" placeholder="Search organizations" data-test="org-search" />
      <span class="flex-1" />
      <span v-if="loaded" class="text-[13px] text-muted-foreground tabular-nums">
        {{ totalItems }} {{ totalItems === 1 ? 'organization' : 'organizations' }}
      </span>
    </div>

    <AppAlert v-if="error" variant="danger" :title="`Couldn't load the organizations. ${error}`">
      <template #action>
        <Button variant="ghost" size="icon-xs" aria-label="Try again" @click="load"><RefreshCw /></Button>
      </template>
    </AppAlert>

    <div class="overflow-clip rounded-xl border">
      <DataTable label="Organizations on this plan" :rows="rows" :loading="loading" :loaded="loaded">
        <TableColumn field="organizationName" label="Organization">
          <template #default="{ row }">
            <RouterLink :to="{ name: 'organization', params: { id: row.organizationId } }" class="font-medium hover:underline">{{ row.organizationName || 'Unnamed organization' }}</RouterLink>
          </template>
        </TableColumn>
        <TableColumn field="statusLabel" label="Status">
          <template #default="{ row }">
            <span class="inline-flex items-center gap-2"><StatusDot :tone="row.tone" />{{ row.statusLabel }}</span>
          </template>
        </TableColumn>
        <TableColumn field="regionName" label="Region" />
        <TableColumn field="gatewayName" label="Pays with" />
        <TableColumn field="period" label="Current period">
          <template #default="{ row }">
            <span class="tabular-nums">{{ row.period }}</span>
          </template>
        </TableColumn>
        <TableColumn field="started" label="Started" align="right" />

        <template #mobile="{ row }">
          <div class="flex flex-col gap-1.5">
            <span class="flex items-center gap-2">
              <RouterLink :to="{ name: 'organization', params: { id: row.organizationId } }" class="flex-1 font-medium hover:underline">{{ row.organizationName || 'Unnamed organization' }}</RouterLink>
              <span class="inline-flex items-center gap-2 text-[13px]"><StatusDot :tone="row.tone" />{{ row.statusLabel }}</span>
            </span>
            <span class="flex flex-wrap gap-3 text-[13px] text-muted-foreground">
              <span>{{ row.regionName }}, {{ row.gatewayName }}</span>
              <span class="tabular-nums">{{ row.period }}</span>
            </span>
          </div>
        </template>

        <template #empty>
          <EmptyState v-if="!error && query" :title="`No organization matches &quot;${query}&quot;`">
            <Button variant="outline" @click="search = ''">Clear search</Button>
          </EmptyState>
          <EmptyState v-else-if="!error" title="No organizations on this plan yet" description="Organizations appear here once they subscribe or an admin assigns them the plan." />
        </template>
      </DataTable>

      <DataPagination
        v-if="loaded && totalItems > 0"
        :page="page"
        :total-pages="totalPages"
        :total-items="totalItems"
        :page-count="items.length"
        :size="size"
        :sizes="pageSizes"
        :noun="['organization', 'organizations']"
        @update:page="value => page = value"
        @update:size="value => { size = value; page = 1 }"
      />
    </div>
  </div>
</template>
