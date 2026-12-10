<script setup lang="ts">
import type { DataColumn } from '@/components/data/columns'
import type { ApplicationSort } from '@/services/applications'
import { RefreshCw } from '@lucide/vue'
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import DataPagination from '@/components/data/DataPagination.vue'
import DataTable from '@/components/data/DataTable.vue'
import SearchInput from '@/components/data/SearchInput.vue'
import StatusCapsule from '@/components/display/StatusCapsule.vue'
import AppAlert from '@/components/feedback/AppAlert.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import PageHeader from '@/components/page/PageHeader.vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { useListPage } from '@/composables/useListPage'
import { listApplications } from '@/services/applications'
import RoleTile from '../../roles/components/RoleTile.vue'
import { applicationListQuery, pageSizes } from '../listQuery'

const list = useListPage(applicationListQuery, listApplications)
const { state, searchText, items, totalItems, totalPages, hasFilters, loading, loaded, error } = list

const columns: DataColumn<ApplicationSort>[] = [
  { key: 'name', label: 'Application' },
  { key: 'features', label: 'Features' },
  { key: 'disabled', label: 'Disabled now' },
  { key: 'status', label: 'Status' },
  { key: 'view', label: 'Actions', align: 'right', class: 'w-24', srOnly: true },
]

const count = (n: number) => `${n} ${n === 1 ? 'feature' : 'features'}`
const rows = computed(() => items.value.map(app => ({
  ...app,
  features: count(app.featureCount),
  disabled: app.disabledFeatureCount === 0 ? 'None' : count(app.disabledFeatureCount),
  to: { name: 'application', params: { id: app.id } },
})))
</script>

<template>
  <PageHeader
    title="Applications"
    description="The products customers subscribe to, and the features each plan can include. Applications and features are set up in code. Here you can switch a feature off for every organization while it's being fixed."
  />

  <Card aria-label="Applications list">
    <div class="flex flex-wrap items-center gap-2 border-b border-line-soft px-4 py-3">
      <SearchInput v-model="searchText" label="Search applications" placeholder="Search name or code" data-test="search" />
      <button
        v-if="hasFilters"
        type="button"
        class="h-9 px-1.5 text-[13px] font-medium text-muted-foreground underline underline-offset-3 hover:text-foreground"
        @click="list.clearFilters"
      >
        Clear search
      </button>
    </div>

    <AppAlert v-if="error" variant="danger" :title="`Couldn't load applications. ${error}`" class="m-4">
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

    <DataTable label="Applications" :columns="columns" :rows="rows" :loading="loading" :loaded="loaded">
      <template #cell-name="{ row }">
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
      <template #cell-disabled="{ row }">
        <span :class="row.disabledFeatureCount === 0 ? 'text-muted-foreground' : 'font-medium'" :data-test="`disabled-${row.code}`">{{ row.disabled }}</span>
      </template>
      <template #cell-status="{ row }">
        <StatusCapsule :on="row.isActive">{{ row.isActive ? 'Active' : 'Inactive' }}</StatusCapsule>
      </template>
      <template #cell-view="{ row }">
        <Button size="sm" variant="outline" as-child>
          <RouterLink :to="row.to" :aria-label="`View ${row.name}`" :data-test="`view-${row.code}`">View</RouterLink>
        </Button>
      </template>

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

      <template #empty>
        <template v-if="!error">
          <EmptyState v-if="hasFilters" :title="`No application matches &quot;${state.search}&quot;`">
            <Button variant="outline" @click="list.clearFilters">Clear search</Button>
          </EmptyState>
          <EmptyState v-else title="No applications yet" description="Applications are added by developers." />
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
      :noun="['application', 'applications']"
      @update:page="page => list.update({ page })"
      @update:size="size => list.update({ size })"
    />
  </Card>
</template>
