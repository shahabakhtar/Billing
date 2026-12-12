<script setup lang="ts">
import type { Application, ApplicationListState } from '@/services/applications'
import { RouterLink } from 'vue-router'
import { tableColumns } from '@/components/data/columns'
import ListTable from '@/components/data/ListTable.vue'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Button } from '@/components/ui/button'
import { listApplications } from '@/services/applications'
import RoleTile from '../../roles/components/RoleTile.vue'

const count = (n: number) => `${n} ${n === 1 ? 'feature' : 'features'}`

function toRow(app: Application) {
  return {
    ...app,
    features: count(app.featureCount),
    disabled: app.disabledFeatureCount === 0 ? 'None' : count(app.disabledFeatureCount),
    to: { name: 'application', params: { id: app.id } },
  }
}

async function fetchRows(state: ApplicationListState) {
  const page = await listApplications(state)
  return { ...page, items: page.items.map(toRow) }
}

const { TableColumn, TableActions } = tableColumns<ReturnType<typeof toRow>>()
</script>

<template>
  <PageHeader
    title="Applications"
    description="The products customers subscribe to, and the features each plan can include. Applications and features are set up in code. Here you can switch a feature off for every organization while it's being fixed."
  />

  <ListTable
    label="Applications"
    :noun="['application', 'applications']"
    :fetch="fetchRows"
    storage-key="applications"
    search-placeholder="Search name or code"
  >
    <TableColumn field="name" label="Application">
      <template #default="{ row }">
        <div class="flex items-center gap-3">
          <RoleTile :name="row.name" />
          <div class="flex flex-col gap-0.5">
            <RouterLink :to="row.to" class="w-fit rounded font-medium outline-none hover:underline focus-visible:ring-2 focus-visible:ring-ring">
              {{ row.name }}
            </RouterLink>
            <span class="text-[13px] text-muted-foreground">{{ row.code }}</span>
          </div>
        </div>
      </template>
    </TableColumn>
    <TableColumn field="features" label="Features" />
    <TableColumn field="disabled" label="Disabled now">
      <template #default="{ row }">
        <span :class="row.disabledFeatureCount === 0 ? 'text-muted-foreground' : 'font-medium'" :data-test="`disabled-${row.code}`">{{ row.disabled }}</span>
      </template>
    </TableColumn>
    <TableColumn field="isActive" label="Status">
      <template #default="{ row }">
        <StatusCapsule :on="row.isActive">{{ row.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
      </template>
    </TableColumn>
    <TableActions width="6rem">
      <template #default="{ row }">
        <Button size="sm" variant="outline" as-child>
          <RouterLink :to="row.to" :aria-label="`View ${row.name}`" :data-test="`view-${row.code}`">View</RouterLink>
        </Button>
      </template>
    </TableActions>

    <template #mobile="{ row }">
      <RouterLink :to="row.to" class="flex w-full flex-col gap-2 text-left">
        <span class="flex items-center gap-3">
          <RoleTile :name="row.name" />
          <span class="flex-1 font-medium">{{ row.name }}</span>
          <StatusCapsule :on="row.isActive">{{ row.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
        </span>
        <span class="flex flex-wrap gap-3.5 pl-12 text-[13px] text-muted-foreground">
          <span>{{ row.features }}</span>
          <span :class="row.disabledFeatureCount > 0 && 'font-medium text-foreground'">Disabled now: {{ row.disabled }}</span>
        </span>
      </RouterLink>
    </template>

    <template #empty="{ filtered, search, clearFilters }">
      <EmptyState v-if="filtered" :title="`No application matches &quot;${search}&quot;`">
        <Button variant="outline" @click="clearFilters">Clear search</Button>
      </EmptyState>
      <EmptyState v-else title="No applications yet" description="Applications are added by developers." />
    </template>
  </ListTable>
</template>
