<script setup lang="ts">
import type { OrganizationInvoice, OrganizationInvoiceQuery } from '@/services/organizations'
import { Info } from '@lucide/vue'
import { useDebounceFn } from '@vueuse/core'
import { computed, onMounted, ref, watch } from 'vue'
import { tableColumns } from '@/components/data/columns'
import DataPagination from '@/components/data/DataPagination.vue'
import DataTable from '@/components/data/DataTable.vue'
import MultiFilterSelect from '@/components/data/MultiFilterSelect.vue'
import SearchInput from '@/components/data/SearchInput.vue'
import DateRangePicker from '@/components/date/DateRangePicker.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { useLocalList } from '@/composables/useLocalList'
import { formatMoney } from '@/lib/format/money'
import { listOrganizationInvoices } from '@/services/organizations'
import { formatDay, invoiceKindLabels, invoiceKindOptions, invoiceStatus, invoiceStatusOptions } from '../organizationOptions'

/** An organization's invoices as a filtered, paged table. Opening one is the page's job. */
const props = defineProps<{ organizationId: string }>()
const emit = defineEmits<{ view: [invoiceId: string] }>()

const sizes = [10, 25, 50] as const
const empty: OrganizationInvoiceQuery = { page: 1, size: 10, search: '', status: [], kind: [], issued: null, due: null, amountMin: '', amountMax: '' }

const list = useLocalList<OrganizationInvoice, OrganizationInvoiceQuery, Awaited<ReturnType<typeof listOrganizationInvoices>>>(
  empty,
  query => listOrganizationInvoices(props.organizationId, query),
)
const { query, result, loading, error, searchText } = list
onMounted(list.start)

const rows = computed(() => result.value?.items ?? [])
const loaded = computed(() => result.value !== null)

const amountMin = ref('')
const amountMax = ref('')
const applyAmounts = useDebounceFn(() => list.change({ amountMin: amountMin.value, amountMax: amountMax.value }), 400)
watch([amountMin, amountMax], applyAmounts)

const filtered = computed(() => !!(query.value.search || query.value.status.length || query.value.kind.length || query.value.issued || query.value.due || query.value.amountMin.trim() || query.value.amountMax.trim()))

function clear() {
  searchText.value = ''
  amountMin.value = ''
  amountMax.value = ''
  list.reset()
}

const { TableColumn, TableActions } = tableColumns<OrganizationInvoice>()
</script>

<template>
  <Card class="gap-0 p-0" aria-label="Invoices list">
    <div class="flex flex-wrap items-center gap-2 border-b border-line-soft px-4 py-3 md:flex-nowrap md:overflow-x-auto" data-test="filter-bar">
      <div class="min-w-[170px] flex-1 md:max-w-[260px]">
        <SearchInput v-model="searchText" label="Search invoices" placeholder="Search invoice number" data-test="invoice-search" class="w-full!" />
      </div>
      <MultiFilterSelect
        :model-value="query.status.length ? query.status : undefined"
        label="Status"
        :options="invoiceStatusOptions"
        data-test="invoice-status-filter"
        @update:model-value="value => list.change({ status: value ?? [] })"
      />
      <MultiFilterSelect
        :model-value="query.kind.length ? query.kind : undefined"
        label="Kind"
        :options="invoiceKindOptions"
        data-test="invoice-kind-filter"
        @update:model-value="value => list.change({ kind: value ?? [] })"
      />
      <div :class="['shrink-0 [&>div]:h-9', query.issued ? 'w-[250px]' : 'w-[130px]']">
        <DateRangePicker
          :model-value="query.issued"
          placeholder="Issued"
          data-test="invoice-issued-filter"
          @update:model-value="value => list.change({ issued: value })"
          @clear="list.change({ issued: null })"
        />
      </div>
      <div :class="['shrink-0 [&>div]:h-9', query.due ? 'w-[250px]' : 'w-[130px]']">
        <DateRangePicker
          :model-value="query.due"
          placeholder="Due"
          data-test="invoice-due-filter"
          @update:model-value="value => list.change({ due: value })"
          @clear="list.change({ due: null })"
        />
      </div>
      <div class="flex shrink-0 items-center gap-1.5">
        <Input v-model="amountMin" inputmode="decimal" placeholder="Min amount" aria-label="Minimum amount" class="h-9 w-[100px] text-[13px]" data-test="invoice-amount-min" />
        <span class="text-muted-foreground" aria-hidden="true">–</span>
        <Input v-model="amountMax" inputmode="decimal" placeholder="Max amount" aria-label="Maximum amount" class="h-9 w-[100px] text-[13px]" data-test="invoice-amount-max" />
      </div>
      <button v-if="filtered" type="button" class="h-9 shrink-0 px-1.5 text-[13px] whitespace-nowrap font-medium text-muted-foreground underline underline-offset-3 hover:text-foreground" data-test="invoice-clear-filters" @click="clear">
        Clear filters
      </button>
    </div>

    <AppAlert v-if="error" variant="danger" :title="`Couldn't load the invoices. ${error}`" class="m-4">
      <template #action>
        <Button variant="outline" size="sm" data-test="invoice-retry" @click="list.reload">Try again</Button>
      </template>
    </AppAlert>

    <DataTable label="Invoices" :rows="rows" :loading="loading" :loaded="loaded">
      <TableColumn field="number" label="Invoice" class="font-medium tabular-nums" />
      <TableColumn field="status" label="Status">
        <template #default="{ row }">
          <span class="inline-flex items-center gap-2"><StatusDot :tone="invoiceStatus(row.status).tone" />{{ invoiceStatus(row.status).label }}</span>
        </template>
      </TableColumn>
      <TableColumn field="kind" label="Kind">
        <template #default="{ row }">{{ invoiceKindLabels[row.kind] }}</template>
      </TableColumn>
      <TableColumn field="issuedAt" label="Issued" class="whitespace-nowrap tabular-nums">
        <template #default="{ row }">{{ formatDay(row.issuedAt) }}</template>
      </TableColumn>
      <TableColumn field="dueOn" label="Due" class="whitespace-nowrap tabular-nums">
        <template #default="{ row }">{{ formatDay(row.dueOn) }}</template>
      </TableColumn>
      <TableColumn field="payableUntil" label="Payable until" class="whitespace-nowrap tabular-nums">
        <template #default="{ row }">{{ formatDay(row.payableUntil) }}</template>
      </TableColumn>
      <TableColumn field="total" label="Amount" align="right" class="tabular-nums">
        <template #default="{ row }">{{ formatMoney(row.total, row.currency) }}</template>
      </TableColumn>
      <TableActions label="View">
        <template #default="{ row }">
          <Tooltip>
            <TooltipTrigger as-child>
              <Button variant="ghost" size="icon-sm" class="rounded-full" :aria-label="`View invoice ${row.number}`" :data-test="`view-${row.number}`" @click="emit('view', row.id)">
                <Info />
              </Button>
            </TooltipTrigger>
            <TooltipContent>View invoice</TooltipContent>
          </Tooltip>
        </template>
      </TableActions>
      <template #empty>
        <template v-if="!error">
          <EmptyState v-if="filtered" title="No invoice matches these filters">
            <Button variant="outline" @click="clear">Clear filters</Button>
          </EmptyState>
          <EmptyState v-else title="No invoices yet" />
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
      :noun="['invoice', 'invoices']"
      @update:page="page => list.change({ page })"
      @update:size="size => list.change({ size })"
    />
  </Card>
</template>
