<script setup lang="ts">
import type { ListFilter } from '@/components/data/types'
import type { InvoiceListItem } from '@/services/invoices'
import { Info } from '@lucide/vue'
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { tableColumns } from '@/components/data/columns'
import ListTable from '@/components/data/ListTable.vue'
import TableActions from '@/components/data/TableActions.vue'
import StatusDot from '@/components/display/StatusDot.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Button } from '@/components/ui/button'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { formatMoney } from '@/lib/format/money'
import { Permissions } from '@/lib/permissions'
import { listInvoices } from '@/services/invoices'
import { useAuthStore } from '@/stores/auth'
import { formatDay, invoiceGatewayOptions, invoiceKindLabels, invoiceKindOptions, invoiceStatus, invoiceStatusOptions } from '@/views/admin/organizations/organizationOptions'
import RecordPaymentDialog from '../components/dialogs/RecordPaymentDialog.vue'

const auth = useAuthStore()
const canRecord = computed(() => auth.can(Permissions.PaymentsRecord))

const filters: ListFilter[] = [
  { key: 'status', label: 'Status', options: invoiceStatusOptions.filter(option => option.value !== 'PartiallyPaid'), multiple: true },
  { key: 'kind', label: 'Kind', options: invoiceKindOptions, multiple: true },
  { key: 'gateway', label: 'Payment', options: invoiceGatewayOptions, multiple: true },
  { key: 'issued', label: 'Issued', options: [], dateRange: true },
  { key: 'due', label: 'Due', options: [], dateRange: true },
]

const table = ref<{ reload: () => void } | null>(null)
const paying = ref<string | null>(null)
const payable = (row: InvoiceListItem) => canRecord.value && (row.status === 'Open' || row.status === 'Overdue')

const { TableColumn } = tableColumns<InvoiceListItem>()
</script>

<template>
  <PageHeader title="Invoices" description="Every invoice of every organization. Cash and bank transfers are recorded here." />

  <ListTable
    ref="table"
    label="Invoices"
    :noun="['invoice', 'invoices']"
    :fetch="listInvoices"
    :filters="filters"
    default-sort="newest"
    storage-key="invoices"
    search-placeholder="Search invoice number or organization"
  >
    <TableColumn field="number" label="Invoice">
      <template #default="{ row }">
        <RouterLink :to="{ name: 'invoice', params: { id: row.id } }" class="font-medium whitespace-nowrap tabular-nums hover:underline" :data-test="`invoice-${row.number}`">{{ row.number }}</RouterLink>
      </template>
    </TableColumn>
    <TableColumn field="organizationName" label="Organization">
      <template #default="{ row }">
        <span class="flex flex-col gap-0.5">
          <RouterLink :to="{ name: 'organization', params: { id: row.organizationId } }" class="font-medium hover:underline">{{ row.organizationName }}</RouterLink>
          <span class="text-xs text-muted-foreground">{{ row.planName }}</span>
        </span>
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
    <TableColumn field="issuedAt" label="Issued" sortable="issued" first-dir="desc" class="whitespace-nowrap tabular-nums">
      <template #default="{ row }">{{ formatDay(row.issuedAt) }}</template>
    </TableColumn>
    <TableColumn field="dueOn" label="Due" sortable="due" class="whitespace-nowrap tabular-nums">
      <template #default="{ row }">{{ formatDay(row.dueOn) }}</template>
    </TableColumn>
    <TableColumn field="total" label="Amount" sortable="amount" first-dir="desc" align="right" class="whitespace-nowrap tabular-nums">
      <template #default="{ row }">{{ formatMoney(row.total, row.currency) }}</template>
    </TableColumn>

    <TableActions>
      <template #default="{ row }">
        <span class="inline-flex items-center justify-end gap-2">
          <Button v-if="payable(row)" variant="outline" size="sm" :data-test="`record-${row.number}`" @click="paying = row.id">Record payment</Button>
          <Tooltip>
            <TooltipTrigger as-child>
              <Button as-child variant="ghost" size="icon-sm" class="rounded-full">
                <RouterLink :to="{ name: 'invoice', params: { id: row.id } }" :aria-label="`View invoice ${row.number}`"><Info /></RouterLink>
              </Button>
            </TooltipTrigger>
            <TooltipContent>View invoice</TooltipContent>
          </Tooltip>
        </span>
      </template>
    </TableActions>

    <template #mobile="{ row }">
      <div class="flex flex-col gap-2">
        <div class="flex flex-wrap items-center gap-2">
          <RouterLink :to="{ name: 'invoice', params: { id: row.id } }" class="flex-1 font-medium tabular-nums">{{ row.number }}</RouterLink>
          <span class="inline-flex items-center gap-2 text-[13px]"><StatusDot :tone="invoiceStatus(row.status).tone" />{{ invoiceStatus(row.status).label }}</span>
        </div>
        <div class="flex items-baseline justify-between gap-3">
          <span class="text-sm">{{ row.organizationName }}</span>
          <span class="font-semibold tabular-nums">{{ formatMoney(row.total, row.currency) }}</span>
        </div>
        <div class="flex flex-wrap items-center justify-between gap-2 text-[13px] text-muted-foreground">
          <span>{{ row.gatewayName }} · Due {{ formatDay(row.dueOn) }}</span>
          <Button v-if="payable(row)" variant="outline" size="sm" @click="paying = row.id">Record payment</Button>
        </div>
      </div>
    </template>

    <template #empty="{ filtered, clearFilters }">
      <EmptyState v-if="filtered" title="No invoice matches these filters" description="Search looks at invoice numbers and organizations.">
        <Button variant="outline" @click="clearFilters">Clear filters</Button>
      </EmptyState>
      <EmptyState v-else title="No invoices yet" description="An organization's first invoice is issued when it is created." />
    </template>
  </ListTable>

  <RecordPaymentDialog :invoice-id="paying" @close="paying = null" @recorded="table?.reload()" />
</template>
