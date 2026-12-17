<script setup lang="ts">
import type { LedgerEntry, OrganizationLedgerQuery } from '@/services/organizations'
import { computed, onMounted } from 'vue'
import { tableColumns } from '@/components/data/columns'
import DataPagination from '@/components/data/DataPagination.vue'
import DataTable from '@/components/data/DataTable.vue'
import FilterSelect from '@/components/data/FilterSelect.vue'
import SearchInput from '@/components/data/SearchInput.vue'
import DateRangePicker from '@/components/date/DateRangePicker.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { useLocalList } from '@/composables/useLocalList'
import { formatMoney } from '@/lib/format/money'
import { listOrganizationLedger } from '@/services/organizations'
import { formatDate } from '@/lib/date'

/** Every invoice and payment of an organization in date order, with what was owed after each, and the totals. */
const props = defineProps<{ organizationId: string }>()
const emit = defineEmits<{ view: [invoiceId: string] }>()

const sizes = [10, 25, 50] as const
const typeOptions = [
  { value: 'invoice', label: 'Invoices' },
  { value: 'payment', label: 'Payments' },
]
const empty: OrganizationLedgerQuery = { page: 1, size: 10, search: '', type: null, period: null }

const list = useLocalList<LedgerEntry, OrganizationLedgerQuery, Awaited<ReturnType<typeof listOrganizationLedger>>>(
  empty,
  query => listOrganizationLedger(props.organizationId, query),
)
const { query, result, loading, error, searchText } = list
onMounted(list.start)

const rows = computed(() => (result.value?.items ?? []).map((entry, index) => ({ ...entry, key: `${entry.invoiceId}-${entry.type}-${entry.date}-${index}` })))
const loaded = computed(() => result.value !== null)
const filtered = computed(() => !!(query.value.search || query.value.type || query.value.period))
const currency = computed(() => result.value?.currency ?? null)
const money = (amount?: number | null) => amount == null || !currency.value ? '—' : formatMoney(amount, currency.value)

function clear() {
  searchText.value = ''
  list.reset()
}

const { TableColumn } = tableColumns<(typeof rows.value)[number]>()
</script>

<template>
  <Card class="gap-0 p-0" aria-label="Payments list">
    <div class="flex flex-wrap items-center gap-2 border-b border-line-soft px-4 py-3 md:flex-nowrap md:overflow-x-auto" data-test="filter-bar">
      <div class="min-w-[170px] flex-1 md:max-w-[260px]">
        <SearchInput v-model="searchText" label="Search the ledger" placeholder="Search invoice number" data-test="ledger-search" class="w-full!" />
      </div>
      <FilterSelect
        :model-value="query.type ?? undefined"
        label="Show"
        :options="typeOptions"
        data-test="ledger-type-filter"
        @update:model-value="value => list.change({ type: (value as 'invoice' | 'payment' | undefined) ?? null })"
      />
      <div :class="['shrink-0 [&>div]:h-9', query.period ? 'w-[250px]' : 'w-[130px]']">
        <DateRangePicker
          :model-value="query.period"
          placeholder="Date"
          data-test="ledger-period-filter"
          @update:model-value="value => list.change({ period: value })"
          @clear="list.change({ period: null })"
        />
      </div>
      <button v-if="filtered" type="button" class="h-9 shrink-0 px-1.5 text-[13px] whitespace-nowrap font-medium text-muted-foreground underline underline-offset-3 hover:text-foreground" data-test="ledger-clear-filters" @click="clear">
        Clear filters
      </button>
    </div>

    <AppAlert v-if="error" variant="danger" :title="`Couldn't load the payments. ${error}`" class="m-4">
      <template #action>
        <Button variant="outline" size="sm" data-test="ledger-retry" @click="list.reload">Try again</Button>
      </template>
    </AppAlert>

    <DataTable label="Invoices and payments" row-key="key" :rows="rows" :loading="loading" :loaded="loaded">
      <TableColumn field="date" label="Date" class="whitespace-nowrap tabular-nums">
        <template #default="{ row }">{{ formatDate(row.date) }}</template>
      </TableColumn>
      <TableColumn field="what" label="What happened">
        <template #default="{ row }">
          <span class="flex flex-col gap-0.5">
            <button type="button" class="w-fit text-left font-medium hover:underline" :data-test="`ledger-open-${row.invoiceNumber}`" @click="emit('view', row.invoiceId)">{{ row.what }}</button>
            <span class="text-xs text-muted-foreground">{{ row.detail }}</span>
          </span>
        </template>
      </TableColumn>
      <TableColumn field="invoiced" label="Invoiced" align="right" class="tabular-nums">
        <template #default="{ row }">{{ row.invoiced == null ? '—' : money(row.invoiced) }}</template>
      </TableColumn>
      <TableColumn field="paid" label="Paid" align="right" class="tabular-nums">
        <template #default="{ row }">{{ row.paid == null ? '—' : money(row.paid) }}</template>
      </TableColumn>
      <TableColumn field="balanceOwed" label="Balance owed" align="right" class="font-medium tabular-nums">
        <template #default="{ row }">{{ money(row.balanceOwed) }}</template>
      </TableColumn>
      <template #mobile="{ row }">
        <button type="button" class="flex min-w-0 flex-1 flex-col gap-0.5 text-left" :data-test="`ledger-open-${row.invoiceNumber}`" @click="emit('view', row.invoiceId)">
          <span class="text-sm font-medium hover:underline">{{ row.what }}</span>
          <span class="text-xs text-muted-foreground">{{ formatDate(row.date) }}<template v-if="row.detail"> · {{ row.detail }}</template></span>
        </button>
        <div class="ml-auto flex shrink-0 flex-col items-end gap-0.5 pl-4">
          <span v-if="row.invoiced != null" class="text-sm tabular-nums">{{ money(row.invoiced) }}</span>
          <span v-if="row.paid != null" class="text-xs text-muted-foreground tabular-nums">Paid {{ money(row.paid) }}</span>
        </div>
      </template>
      <template #empty>
        <template v-if="!error">
          <EmptyState v-if="filtered" title="Nothing matches these filters">
            <Button variant="outline" @click="clear">Clear filters</Button>
          </EmptyState>
          <EmptyState v-else title="No invoices or payments yet" description="Payments appear here once they are recorded." />
        </template>
      </template>
    </DataTable>

    <DataPagination
      v-if="result && result.totalItems > 0"
      :page="query.page"
      :total-pages="Math.max(1, result.totalPages)"
      :total-items="result.totalItems"
      :page-count="rows.length"
      :size="query.size"
      :sizes="sizes"
      :noun="['entry', 'entries']"
      @update:page="page => list.change({ page })"
      @update:size="size => list.change({ size })"
    />

    <p v-if="result" class="m-0 flex flex-wrap gap-x-6 gap-y-1 border-t border-line-soft px-4 py-3 text-[13px] text-muted-foreground" data-test="ledger-totals">
      <span>Invoiced <span class="font-medium text-foreground tabular-nums">{{ money(result.totalInvoiced) }}</span></span>
      <span>Paid <span class="font-medium text-foreground tabular-nums">{{ money(result.totalPaid) }}</span></span>
      <span>Balance owed <span class="font-medium text-foreground tabular-nums">{{ money(result.balanceOwed) }}</span></span>
    </p>
  </Card>
</template>
