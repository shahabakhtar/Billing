<script setup lang="ts">
import type { OrganizationInvoice, OrganizationInvoiceQuery } from '@/services/organizations'
import { computed, onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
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
import { useLocalList } from '@/composables/useLocalList'
import { formatMoney } from '@/lib/format/money'
import { Permissions } from '@/lib/permissions'
import { listOrganizationInvoices } from '@/services/organizations'
import { useAuthStore } from '@/stores/auth'
import RecordPaymentDialog from '@/views/admin/invoices/components/dialogs/RecordPaymentDialog.vue'
import { formatDay, invoiceGatewayOptions, invoiceKindLabels, invoiceKindOptions, invoiceStatus, invoiceStatusOptions } from '../organizationOptions'

const props = defineProps<{ organizationId: string }>()
const emit = defineEmits<{ reload: [] }>()

const auth = useAuthStore()
const canRecord = computed(() => auth.can(Permissions.PaymentsRecord))
const payable = (row: OrganizationInvoice) => canRecord.value && (row.status === 'Open' || row.status === 'Overdue')

const paying = ref<string | null>(null)

const sizes = [10, 25, 50] as const
const empty: OrganizationInvoiceQuery = { page: 1, size: 10, search: '', status: [], kind: [], gateway: [], issued: null, due: null, amountMin: '', amountMax: '' }

const list = useLocalList<OrganizationInvoice, OrganizationInvoiceQuery, Awaited<ReturnType<typeof listOrganizationInvoices>>>(
  empty,
  query => listOrganizationInvoices(props.organizationId, query),
)
const { query, result, loading, error, searchText } = list
onMounted(list.start)

const rows = computed(() => result.value?.items ?? [])
const loaded = computed(() => result.value !== null)
const filtered = computed(() => !!(query.value.search || query.value.status.length || query.value.kind.length || query.value.gateway.length || query.value.issued || query.value.due))

function clear() {
  searchText.value = ''
  list.reset()
}

function recorded() {
  list.reload()
  emit('reload')
}

const { TableColumn, TableActions } = tableColumns<OrganizationInvoice>()
</script>

<template>
  <Card class="gap-0 p-0" aria-label="Invoices list">
    <div class="flex flex-wrap items-center gap-2 border-b border-line-soft px-4 py-3">
      <div class="flex flex-wrap items-center gap-2">
        <SearchInput v-model="searchText" label="Search invoices" placeholder="Search invoice number" data-test="invoice-search" class="w-full!" />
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
        <MultiFilterSelect
          :model-value="query.gateway.length ? query.gateway : undefined"
          label="Payment"
          :options="invoiceGatewayOptions"
          data-test="invoice-gateway-filter"
          @update:model-value="value => list.change({ gateway: value ?? [] })"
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
        <button
          v-if="filtered"
          type="button"
          class="h-9 px-1.5 text-[13px] font-medium text-muted-foreground underline underline-offset-3 hover:text-foreground"
          data-test="invoice-clear-filters"
          @click="clear"
        >
          Clear filters
        </button>
      </div>
    </div>

    <AppAlert v-if="error" variant="danger" :title="`Couldn't load the invoices. ${error}`" class="m-4">
      <template #action>
        <Button variant="outline" size="sm" data-test="invoice-retry" @click="list.reload">Try again</Button>
      </template>
    </AppAlert>

    <DataTable label="Invoices" :rows="rows" :loading="loading" :loaded="loaded">
      <TableColumn field="number" label="Invoice">
        <template #default="{ row }">
          <RouterLink :to="{ name: 'invoice', params: { id: row.id } }" class="font-medium whitespace-nowrap tabular-nums hover:underline" :data-test="`invoice-${row.number}`">{{ row.number }}</RouterLink>
        </template>
      </TableColumn>
      <TableColumn field="status" label="Status">
        <template #default="{ row }">
          <span class="inline-flex items-center gap-2"><StatusDot :tone="invoiceStatus(row.status).tone" />{{ invoiceStatus(row.status).label }}</span>
        </template>
      </TableColumn>
      <TableColumn field="kind" label="Kind">
        <template #default="{ row }">{{ invoiceKindLabels[row.kind] }}</template>
      </TableColumn>
      <TableColumn field="gatewayName" label="Payment">
        <template #default="{ row }"><span :data-test="`gateway-${row.number}`">{{ row.gatewayName }}</span></template>
      </TableColumn>
      <TableColumn field="issuedAt" label="Issued" class="whitespace-nowrap tabular-nums">
        <template #default="{ row }">{{ formatDay(row.issuedAt) }}</template>
      </TableColumn>
      <TableColumn field="dueOn" label="Due" class="whitespace-nowrap tabular-nums">
        <template #default="{ row }">{{ formatDay(row.dueOn) }}</template>
      </TableColumn>
      <TableColumn field="total" label="Amount" align="right" class="whitespace-nowrap tabular-nums">
        <template #default="{ row }">{{ formatMoney(row.total, row.currency) }}</template>
      </TableColumn>
      <TableActions>
        <template #default="{ row }">
          <span class="inline-flex items-center justify-end gap-2">
            <Button v-if="payable(row)" variant="outline" size="sm" :data-test="`record-${row.number}`" @click="paying = row.id">Record payment</Button>
          </span>
        </template>
      </TableActions>

      <template #mobile="{ row }">
        <div class="flex flex-col gap-2">
          <div class="flex flex-wrap items-center gap-2">
            <RouterLink :to="{ name: 'invoice', params: { id: row.id } }" class="flex-1 font-medium tabular-nums hover:underline">{{ row.number }}</RouterLink>
            <span class="inline-flex items-center gap-2 text-[13px]"><StatusDot :tone="invoiceStatus(row.status).tone" />{{ invoiceStatus(row.status).label }}</span>
          </div>
          <div class="flex items-baseline justify-between gap-3">
            <span class="text-sm text-muted-foreground">{{ invoiceKindLabels[row.kind] }} · {{ row.gatewayName }}</span>
            <span class="font-semibold tabular-nums">{{ formatMoney(row.total, row.currency) }}</span>
          </div>
          <div class="flex flex-wrap items-center justify-between gap-2 text-[13px] text-muted-foreground">
            <span>Due {{ formatDay(row.dueOn) }}</span>
            <Button v-if="payable(row)" variant="outline" size="sm" @click="paying = row.id">Record payment</Button>
          </div>
        </div>
      </template>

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

  <RecordPaymentDialog :invoice-id="paying" @close="paying = null" @recorded="recorded" />
</template>
