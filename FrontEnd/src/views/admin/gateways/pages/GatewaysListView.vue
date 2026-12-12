<script setup lang="ts">
import type { Gateway, GatewayListState } from '@/services/gateways'
import { ref } from 'vue'
import { tableColumns } from '@/components/data/columns'
import ListTable from '@/components/data/ListTable.vue'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Button } from '@/components/ui/button'
import { listGateways } from '@/services/gateways'
import RoleTile from '../../roles/components/RoleTile.vue'
import GatewayDetailsDialog from '../components/dialogs/GatewayDetailsDialog.vue'

function toRow(gateway: Gateway) {
  return {
    ...gateway,
    type: gateway.isCash ? 'Cash, recorded by an admin' : 'Online',
    merchant: gateway.isMerchantOfRecord ? 'Yes' : 'No',
  }
}

async function fetchRows(state: GatewayListState) {
  const page = await listGateways(state)
  return { ...page, items: page.items.map(toRow) }
}

const { TableColumn, TableActions } = tableColumns<ReturnType<typeof toRow>>()

const viewing = ref<string | null>(null)
</script>

<template>
  <PageHeader
    title="Gateways"
    description="The ways customers can pay. Gateways are set up in code, so this list is read-only. Choose which ones each region offers on the Regions page."
  />

  <ListTable
    label="Gateways"
    :noun="['gateway', 'gateways']"
    :fetch="fetchRows"
    storage-key="gateways"
    search-placeholder="Search name or code"
  >
    <TableColumn field="name" label="Gateway">
      <template #default="{ row }">
        <div class="flex items-center gap-3">
          <RoleTile :name="row.name" />
          <div class="flex flex-col gap-0.5">
            <button type="button" class="w-fit rounded text-left font-medium outline-none hover:underline focus-visible:ring-2 focus-visible:ring-ring" @click="viewing = row.id">
              {{ row.name }}
            </button>
            <span class="text-[13px] text-muted-foreground">{{ row.code }}</span>
          </div>
        </div>
      </template>
    </TableColumn>
    <TableColumn field="type" label="Type" />
    <TableColumn field="merchant" label="Merchant of record" />
    <TableColumn field="isActive" label="Status">
      <template #default="{ row }">
        <StatusCapsule :on="row.isActive">{{ row.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
      </template>
    </TableColumn>
    <TableActions width="6rem">
      <template #default="{ row }">
        <Button size="sm" variant="outline" :aria-label="`View ${row.name}`" :data-test="`view-${row.code}`" @click="viewing = row.id">View</Button>
      </template>
    </TableActions>

    <template #mobile="{ row }">
      <button type="button" class="flex w-full flex-col gap-2 text-left" @click="viewing = row.id">
        <span class="flex items-center gap-3">
          <RoleTile :name="row.name" />
          <span class="flex-1 font-medium">{{ row.name }}</span>
          <StatusCapsule :on="row.isActive">{{ row.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
        </span>
        <span class="flex flex-wrap gap-3.5 pl-12 text-[13px] text-muted-foreground">
          <span>{{ row.type }}</span>
          <span>Merchant of record: {{ row.merchant }}</span>
        </span>
      </button>
    </template>

    <template #empty="{ filtered, search, clearFilters }">
      <EmptyState v-if="filtered" :title="`No gateway matches &quot;${search}&quot;`">
        <Button variant="outline" @click="clearFilters">Clear search</Button>
      </EmptyState>
      <EmptyState v-else title="No gateways yet" description="Gateways are added by developers." />
    </template>
  </ListTable>

  <GatewayDetailsDialog :gateway-id="viewing" @close="viewing = null" />
</template>
